using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

using HereticalSolutions.Logging;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// The process tree root: program library, process registry (32-bit
	/// handles), child spawning, hot reload, and the scheduler that pumps all
	/// processes. All processes of a host share the opcode table, bindings,
	/// type registry and clock — one consistent environment.
	/// </summary>
	public sealed class DiligentHost
	{
		private readonly DiligentOpcodeTable opcodes;

		private readonly IDiligentScheduler scheduler;

		private readonly IDiligentTypeConversions conversions;

		private readonly IDiligentClock clock;

		private readonly ILogger logger;

		private readonly DiligentBindingTable bindings;

		private readonly IDiligentTypeRegistry typeRegistry;

		private readonly DiligentProcessOptions defaultOptions;

		private readonly Dictionary<string, DiligentProgram> programLibrary =
			new Dictionary<string, DiligentProgram>(StringComparer.Ordinal);

		private readonly Dictionary<int, DiligentStackMachine> processes =
			new Dictionary<int, DiligentStackMachine>();

		private int nextProcessHandle = 1;

		private DiligentBlackboard blackboard;

		public DiligentHost(
			DiligentOpcodeTable opcodes,
			IDiligentScheduler scheduler = null,
			IDiligentTypeConversions conversions = null,
			IDiligentClock clock = null,
			ILogger logger = null,
			DiligentBindingTable bindings = null,
			IDiligentTypeRegistry typeRegistry = null,
			DiligentProcessOptions defaultOptions = null)
		{
			if (!opcodes.IsFrozen)
				throw new InvalidOperationException(
					"OPCODE TABLE MUST BE FROZEN BEFORE BUILDING A HOST");

			this.opcodes = opcodes;

			this.scheduler = scheduler ?? new DiligentUpdateScheduler();

			this.conversions = conversions;

			this.clock = clock;

			this.logger = logger;

			this.bindings = bindings;

			this.typeRegistry = typeRegistry;

			this.defaultOptions = defaultOptions;
		}

		public IDiligentScheduler Scheduler => scheduler;

		/// <summary>Opt-in shared blackboard (created on first access).</summary>
		public DiligentBlackboard Blackboard => blackboard ??= new DiligentBlackboard();

		#region Program library

		/// <summary>Verify and register a program under a name (SPAWN source).</summary>
		public void RegisterProgram(string name, DiligentProgram program)
		{
			if (!DiligentProgramVerifier.Verify(program, out var errors))
			{
				throw new InvalidOperationException(
					$"PROGRAM '{name}' FAILED VERIFICATION:\n  " +
					string.Join("\n  ", Array.ConvertAll(errors, e => e.ToString())));
			}

			programLibrary[name] = program;
		}

		public bool TryGetProgram(string name, out DiligentProgram program)
			=> programLibrary.TryGetValue(name, out program);

		#endregion

		#region Processes

		/// <summary>Create a process (machine), register it, attach it to the
		/// host scheduler. It starts Idle (no program loaded).</summary>
		public DiligentStackMachine CreateProcess(DiligentProcessOptions options = null)
		{
			var machine = new DiligentStackMachine(
				opcodes,
				conversions: conversions,
				logger: logger,
				options: options ?? defaultOptions,
				clock: clock,
				bindings: bindings,
				typeRegistry: typeRegistry,
				host: this)
			{
				Handle = nextProcessHandle++
			};

			processes.Add(machine.Handle, machine);

			scheduler.Attach(machine);

			return machine;
		}

		/// <summary>Create a child process, load the named program, and park it
		/// (Paused) until PSTART. Returns null if the program is unknown.</summary>
		public DiligentStackMachine SpawnChild(DiligentStackMachine parent, string programName)
		{
			if (!programLibrary.TryGetValue(programName, out var program))
				return null;

			var child = CreateProcess(parent?.Options);

			child.LoadProgramTrusted(program);

			child.Pause();

			return child;
		}

		public bool TryGetProcess(int handle, out DiligentStackMachine machine)
			=> processes.TryGetValue(handle, out machine);

		public bool DestroyProcess(int handle)
		{
			if (!processes.TryGetValue(handle, out var machine))
				return false;

			machine.Stop();

			machine.Clear();

			scheduler.Detach(machine);

			processes.Remove(handle);

			return true;
		}

		/// <summary>Hot reload: stop, clear, load the new program, optionally
		/// restart. State does not migrate (v1) — carry over via globals/PSET.</summary>
		public void Reload(DiligentStackMachine process, DiligentProgram program, bool start = true)
		{
			process.Stop();

			process.Clear();

			process.LoadProgram(program);

			if (!start)
				process.Pause();
		}

		public IReadOnlyDictionary<int, DiligentStackMachine> Processes => processes;

		#endregion

		#region Driving

		/// <summary>Tick every attached process once with the given budget.</summary>
		public int Tick(int budget) => scheduler is DiligentUpdateScheduler update
			? update.Tick(budget)
			: throw new InvalidOperationException(
				"HOST TICK REQUIRES AN UpdateScheduler (or pump your own scheduler)");

		/// <summary>Run all processes to completion asynchronously. Processes
		/// spawned mid-run are picked up on the next pass.</summary>
		public async Task RunAllAsync(AsyncExecutionContext asyncContext = null)
		{
			while (true)
			{
				var snapshot = new List<DiligentStackMachine>(processes.Values);

				var running = new List<Task>();

				bool anyActive = false;

				foreach (var machine in snapshot)
				{
					if (machine.Status == EDiligentExecutionStatus.Running)
					{
						anyActive = true;

						running.Add(machine.RunAsync(asyncContext));
					}
					else if (machine.Status == EDiligentExecutionStatus.Paused)
					{
						anyActive = true; // may be PSTARTed later — keep looping
					}
				}

				if (!anyActive)
					break;

				if (running.Count > 0)
				{
					await Task.WhenAll(running).ConfigureAwait(false);
				}
				else
				{
					// All machines paused — wait for a PSTART. Task.Delay (not
					// Task.Yield) so the continuation never captures the caller's
					// synchronization context (Unity main-thread deadlock).
					var token = asyncContext?.CancellationToken
						?? default(System.Threading.CancellationToken);

					await Task.Delay(1, token).ConfigureAwait(false);
				}
			}
		}

		#endregion
	}
}
