using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

using HereticalSolutions.Logging;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// The DiligentVM execution driver: owns the program, global frame,
	/// dispatch table, and the process's fibers. Fibers are cooperatively
	/// scheduled — a fiber runs until it suspends, halts, yields, or the tick
	/// budget is exhausted; round-robin order is deterministic (ascending ids).
	///
	/// One process = one owner scheduler; no internal locks — cross-thread
	/// input goes through the mailbox.
	/// </summary>
	public sealed class DiligentStackMachine
	{
		private readonly DiligentOpcodeTable opcodes;

		private readonly IDiligentTypeConversions conversions;

		private readonly IDiligentClock clock;

		private readonly ILogger logger;

		private readonly DiligentProcessOptions options;

		private readonly DiligentBindingTable bindings;

		private readonly IDiligentTypeRegistry typeRegistry;

		private readonly DiligentExecutionContext executionContext;

		private readonly List<DiligentFiber> fibers = new List<DiligentFiber>(4);

		private readonly DiligentMailbox mailbox = new DiligentMailbox();

		private readonly Dictionary<int, List<DiligentEventHandler>> eventHandlers =
			new Dictionary<int, List<DiligentEventHandler>>();

		private readonly DiligentHost host;

		private DiligentProgram program;

		private DiligentValue[] globals;

		private DiligentVariableBinding[] globalBindings;

		private DiligentEventBinding[] localEvents;

		private int nextFiberId;

		private int roundRobinIndex = -1;

		private EDiligentExecutionStatus status;

		#region Instrumentation

		private const int TRACE_CAPACITY = 128;

		private readonly int[] traceFiberIds = new int[TRACE_CAPACITY];

		private readonly int[] tracePcs = new int[TRACE_CAPACITY];

		private readonly ushort[] traceOps = new ushort[TRACE_CAPACITY];

		private int traceWriteIndex;

		private int traceCount;

		/// <summary>Ring-buffer trace of the last executed (fiber, pc, opcode)
		/// triples. On by default — 3 array writes per instruction.</summary>
		public bool TraceRingEnabled = true;

		/// <summary>Total instructions executed by this process since load.</summary>
		public long TotalInstructionsExecuted { get; private set; }

		/// <summary>Serializes Tick against cross-thread PSET/PGET (and other
		/// control ops). Held for a whole tick — never per instruction.</summary>
		public object TickSyncRoot { get; } = new object();

		/// <summary>Breakpoint predicate (machine, fiberId, pc) → hit. Null =
		/// disabled (single null check in the hot loop).</summary>
		internal Func<DiligentStackMachine, int, int, bool> breakpointPredicate;

		/// <summary>Fired when a breakpoint pauses the process (fiberId, pc).</summary>
		public event Action<int, int> OnBreakpointHit;

		#endregion

		public DiligentStackMachine(
			DiligentOpcodeTable opcodes,
			IDiligentTypeConversions conversions = null,
			ILogger logger = null,
			DiligentProcessOptions options = null,
			IDiligentClock clock = null,
			DiligentBindingTable bindings = null,
			IDiligentTypeRegistry typeRegistry = null,
			DiligentHost host = null)
		{
			if (!opcodes.IsFrozen)
				throw new InvalidOperationException(
					"OPCODE TABLE MUST BE FROZEN BEFORE BUILDING A MACHINE");

			this.opcodes = opcodes;

			this.conversions = conversions ?? new DiligentTypeConversions();

			this.clock = clock ?? DiligentSystemClock.Instance;

			this.logger = logger;

			this.options = options ?? DiligentProcessOptions.Default;

			this.bindings = bindings ?? DiligentBindingTable.Empty;

			this.typeRegistry = typeRegistry ?? new DiligentTypeRegistry();

			this.host = host;

			executionContext = new DiligentExecutionContext
			{
				Machine = this
			};

			status = EDiligentExecutionStatus.Idle;
		}

		#region State

		public DiligentProgram Program => program;

		public DiligentValue[] Globals => globals;

		public IDiligentTypeConversions Conversions => conversions;

		public IDiligentClock Clock => clock;

		public ILogger Logger => logger;

		public DiligentProcessOptions Options => options;

		public DiligentBindingTable Bindings => bindings;

		public IDiligentTypeRegistry TypeRegistry => typeRegistry;

		public DiligentMailbox Mailbox => mailbox;

		/// <summary>The host that created this process (null for standalone machines).</summary>
		public DiligentHost Host => host;

		/// <summary>Process handle in the host's registry (-1 for standalone machines).</summary>
		public int Handle { get; internal set; } = -1;

		public EDiligentExecutionStatus Status => status;

		public DiligentFiber MainFiber => fibers.Count > 0 ? fibers[0] : null;

		public IReadOnlyList<DiligentFiber> Fibers => fibers;

		/// <summary>Host variable bindings parallel to <see cref="Globals"/>
		/// (null entries = plain slots).</summary>
		public DiligentVariableBinding[] GlobalBindings => globalBindings;

		/// <summary>
		/// The main fiber's final slot 0, captured when it halted. Processes
		/// return values to their parent/joining host through this (PJOIN).
		/// Null until the main fiber halts.
		/// </summary>
		public DiligentValue ExitCode { get; private set; }

		/// <summary>
		/// A copy of the main fiber's slot frame captured the moment it died
		/// (dead fibers are swept; this preserves the final state for
		/// inspection — tests, debugging, and the debug view).
		/// The buffer is reused across runs (grow-only) — do not retain it.
		/// Null while the main fiber is alive or no program is loaded.
		/// </summary>
		public DiligentValue[] MainFiberExitFrame => mainFiberExitFrame;

		/// <summary>Slots in <see cref="MainFiberExitFrame"/> that are valid.</summary>
		public int MainFiberExitFrameLength { get; private set; }

		private DiligentValue[] mainFiberExitFrame;

		/// <summary>Raised when a fiber faults (fault policy v1: the process
		/// faults with it). Status is Faulted by the time this fires.</summary>
		public event Action<DiligentRuntimeFaultException> OnFault;

		#endregion

		#region Loading

		/// <summary>Verify and load a program. Invalid programs throw with the
		/// full error list; nothing is loaded.</summary>
		public void LoadProgram(DiligentProgram program)
		{
			if (!DiligentProgramVerifier.Verify(program, out var errors))
			{
				throw new InvalidOperationException(
					$"PROGRAM '{program.Name}' FAILED VERIFICATION:\n  " +
					string.Join("\n  ", Array.ConvertAll(errors, e => e.ToString())));
			}

			LoadProgramTrusted(program);
		}

		/// <summary>Load without verification (programs from trusted compilers).</summary>
		public void LoadProgramTrusted(DiligentProgram program)
		{
			ReleaseAllFibers();

			this.program = program;

			globals = new DiligentValue[program.GlobalSlots];

			WireGlobalBindings(program);

			AttachMailboxToEvents();

			CreateLocalEvents(program);

			nextFiberId = 0;

			roundRobinIndex = -1;

			var mainFiber = new DiligentFiber(nextFiberId++);

			mainFiber.Initialize(program);

			fibers.Add(mainFiber);

			status = EDiligentExecutionStatus.Running;
		}

		private void CreateLocalEvents(DiligentProgram program)
		{
			var declared = program.Metadata?.DeclaredEvents;

			if (declared == null || declared.Length == 0)
			{
				localEvents = new DiligentEventBinding[0];

				return;
			}

			int hostEventCount = bindings.EventCount;

			localEvents = new DiligentEventBinding[declared.Length];

			for (int i = 0; i < declared.Length; i++)
			{
				var local = new DiligentEventBinding(
					hostEventCount + i,
					declared[i],
					0,
					System.Type.EmptyTypes);

				local.AttachMailbox(mailbox);

				localEvents[i] = local;
			}
		}

		/// <summary>Resolve an event binding id to a binding: ids below the
		/// host's event count are host events; ids at/above it are this
		/// process's script-declared local events.</summary>
		public DiligentEventBinding ResolveEvent(int bindingId)
		{
			int hostCount = bindings.EventCount;

			if (bindingId < hostCount)
				return bindings.GetEvent(bindingId);

			int localIndex = bindingId - hostCount;

			if (localIndex < 0 || localEvents == null || localIndex >= localEvents.Length)
				throw new System.ArgumentOutOfRangeException(nameof(bindingId),
					$"EVENT BINDING ID {bindingId} OUT OF RANGE (host: {hostCount}, local: {localEvents?.Length ?? 0})");

			return localEvents[localIndex];
		}

		/// <summary>Find a live/suspended fiber by id (fiber join).</summary>
		public bool TryGetFiber(int fiberId, out DiligentFiber fiber)
		{
			for (int i = 0; i < fibers.Count; i++)
			{
				if (fibers[i].Id == fiberId)
				{
					fiber = fibers[i];

					return true;
				}
			}

			fiber = null;

			return false;
		}

		private void WireGlobalBindings(DiligentProgram program)
		{
			globalBindings = new DiligentVariableBinding[program.GlobalSlots];

			var names = program.GlobalNames;

			int count = names.Length < program.GlobalSlots
				? names.Length
				: program.GlobalSlots;

			for (int i = 0; i < count; i++)
			{
				if (names[i] != null
					&& bindings.TryGetVariable(names[i], out var binding))
				{
					globalBindings[i] = binding;
				}
			}
		}

		private void AttachMailboxToEvents()
		{
			var eventBindings = bindings.Events;

			for (int i = 0; i < eventBindings.Length; i++)
				eventBindings[i].AttachMailbox(mailbox);
		}

		private void DetachMailboxFromEvents()
		{
			var eventBindings = bindings.Events;

			for (int i = 0; i < eventBindings.Length; i++)
				eventBindings[i].DetachMailbox(mailbox);
		}

		/// <summary>REPL/debug facility: run a one-shot snippet on THIS machine,
		/// replacing the current program (destructive — for paused/stopped
		/// processes and REPL tooling). Returns the snippet's exit code.</summary>
		public DiligentValue ExecuteImmediate(DiligentProgram snippet)
		{
			LoadProgramTrusted(snippet);

			Run();

			return ExitCode;
		}

		public void Clear()
		{
			ReleaseAllFibers();

			DetachMailboxFromEvents();

			mailbox.Clear();

			program = null;

			globals = null;

			globalBindings = null;

			ExitCode = DiligentValue.Null;

			MainFiberExitFrameLength = 0;

			status = EDiligentExecutionStatus.Idle;
		}

		/// <summary>
		/// Write a program argument into the main fiber's entry frame slot.
		/// Call after LoadProgram, before the first Tick — this is how the host
		/// passes arguments to a process (e.g. SPAWN parameterization).
		/// </summary>
		public void SetEntryArgument(int index, in DiligentValue value)
		{
			var mainFiber = MainFiber;

			if (mainFiber == null || mainFiber.CurrentSlots == null)
				throw new InvalidOperationException("NO PROGRAM LOADED");

			if (index < 0 || index >= mainFiber.CurrentSlots.Length)
				throw new ArgumentOutOfRangeException(nameof(index));

			mainFiber.CurrentSlots[index] = value;
		}

		#endregion

		#region Fibers

		/// <summary>Spawn a fiber at a program address (event handlers, async
		/// functions, tests). Args are copied into the new frame's slots
		/// 0..n-1. The fiber joins the round-robin immediately.</summary>
		public DiligentFiber SpawnFiber(int address, params DiligentValue[] args)
		{
			if (program == null)
				throw new InvalidOperationException("NO PROGRAM LOADED");

			if (address < 0 || address >= program.Code.Length)
				throw new ArgumentOutOfRangeException(nameof(address),
					$"ADDRESS {address} OUT OF RANGE (code: {program.Code.Length})");

			var fiber = new DiligentFiber(nextFiberId++);

			fiber.Initialize(address, program.RequiredSlots);

			if (args != null)
			{
				var slots = fiber.CurrentSlots;

				for (int a = 0; a < args.Length && a < slots.Length; a++)
					slots[a] = args[a];
			}

			fibers.Add(fiber);

			if (status == EDiligentExecutionStatus.Idle)
				status = EDiligentExecutionStatus.Running;

			return fiber;
		}

		/// <summary>Suspend a fiber behind a resumption (used by handlers).</summary>
		public void SuspendFiber(DiligentFiber fiber, IDiligentResumption resumption)
		{
			fiber.SuspendWith(resumption);
		}

		#endregion

		#region Event handlers

		/// <summary>Register an `on` handler: when the event's signal is
		/// drained, a fiber spawns at <paramref name="address"/> with the
		/// payload as frame args.</summary>
		public void RegisterEventHandler(int eventId, int address, int arity)
		{
			if (!eventHandlers.TryGetValue(eventId, out var list))
			{
				list = new List<DiligentEventHandler>(2);

				eventHandlers.Add(eventId, list);
			}

			list.Add(new DiligentEventHandler(address, arity));
		}

		public bool UnregisterEventHandler(int eventId, int address)
		{
			if (!eventHandlers.TryGetValue(eventId, out var list))
				return false;

			for (int i = 0; i < list.Count; i++)
			{
				if (list[i].Address == address)
				{
					list.RemoveAt(i);

					return true;
				}
			}

			return false;
		}

		/// <summary>Drain pending event signals: resume waiting fibers
		/// (fan-out) and spawn handler fibers. Owner-thread only, called at
		/// tick safe points.</summary>
		private void DrainMailbox()
		{
			while (mailbox.TryDequeue(out var signal))
			{
				for (int f = 0; f < fibers.Count; f++)
				{
					if (fibers[f].Resumption is DiligentEventResumption resumption
						&& resumption.EventId == signal.EventId
						&& !resumption.Received)
					{
						resumption.Signal(signal.Payload);
					}
				}

				if (eventHandlers.TryGetValue(signal.EventId, out var handlers))
				{
					for (int h = 0; h < handlers.Count; h++)
					{
						var handler = handlers[h];

						var args = new DiligentValue[handler.Arity];

						for (int a = 0; a < handler.Arity; a++)
							args[a] = signal.Payload[a];

						SpawnFiber(handler.Address, args);
					}
				}
			}
		}

		#endregion

		#region Controls

		public void Pause()
		{
			if (status == EDiligentExecutionStatus.Running)
				status = EDiligentExecutionStatus.Paused;
		}

		public void Resume()
		{
			if (status == EDiligentExecutionStatus.Paused)
				status = EDiligentExecutionStatus.Running;
		}

		public void Stop()
		{
			if (status == EDiligentExecutionStatus.Running
				|| status == EDiligentExecutionStatus.Paused)
			{
				for (int i = 0; i < fibers.Count; i++)
					fibers[i].Clear();

				status = EDiligentExecutionStatus.Finished;
			}
		}

		#endregion

		#region Execution

		/// <summary>Execute at most <paramref name="budget"/> instructions,
		/// round-robin across runnable fibers. Returns instructions executed.</summary>
		public int Tick(int budget)
		{
			lock (TickSyncRoot)
			{
				return TickInternal(budget);
			}
		}

		private int TickInternal(int budget)
		{
			if (status != EDiligentExecutionStatus.Running)
				return 0;

			if (options.MaxInstructionsPerTick > 0
				&& budget > options.MaxInstructionsPerTick)
			{
				budget = options.MaxInstructionsPerTick;
			}

			SweepDeadFibers();

			DrainMailbox();

			ResumeReadyFibers();

			// A process is Finished when it has no fibers at all — live or
			// suspended. Suspended fibers stay in the list, so an empty list
			// means nothing can ever run again. A process serving events must
			// keep a fiber alive (the compiler emits a top-level park for
			// programs with `on` handlers).
			if (fibers.Count == 0)
			{
				status = EDiligentExecutionStatus.Finished;

				return 0;
			}

			int spent = 0;

			while (spent < budget && status == EDiligentExecutionStatus.Running)
			{
				var fiber = NextRunnableFiber();

				if (fiber == null)
					break;

				executionContext.Fiber = fiber;

				while (spent < budget && fiber.State == EDiligentFiberState.Running)
				{
					spent++;

					if (!ExecuteOne(fiber))
						break;
				}
			}

			SweepDeadFibers();

			if (fibers.Count == 0 && status == EDiligentExecutionStatus.Running)
				status = EDiligentExecutionStatus.Finished;

			TotalInstructionsExecuted += spent;

			return spent;
		}

		/// <summary>Execute exactly one instruction (if running).</summary>
		public int Step() => Tick(1);

		/// <summary>Run to completion on the calling thread. Throws
		/// DiligentSuspensionException if every live fiber is suspended on
		/// something that can never resolve synchronously (loud failure — no
		/// silent hangs).</summary>
		public void Run()
		{
			while (status == EDiligentExecutionStatus.Running)
			{
				// Tick first: it drains the mailbox and resumes ready fibers,
				// so a suspended fiber whose signal is already queued is not
				// mistaken for an unresolvable suspension.
				Tick(int.MaxValue);

				// Tick may have faulted or finished the process — never
				// overwrite a terminal status.
				if (status != EDiligentExecutionStatus.Running)
					break;

				if (fibers.Count == 0)
				{
					status = EDiligentExecutionStatus.Finished;

					break;
				}

				if (FindRunnableFiber() == null)
				{
					var suspended = fibers[0];

					throw new DiligentSuspensionException(
						$"ALL {fibers.Count} FIBER(S) SUSPENDED IN SYNCHRONOUS RUN " +
						$"(first: fiber {suspended.Id}, state {suspended.State}, PC {suspended.PC}) — " +
						"nothing can resume them on this thread. Use RunAsync or a scheduler.",
						suspended.Id,
						suspended.PC,
						program.Debug?.FormatLocation(suspended.PC));
				}
			}
		}

		/// <summary>
		/// Run to completion, awaiting timer/event/task resumptions as needed.
		/// Between ticks, sleeps until the nearest timer deadline (capped) or
		/// yields. Cancellation via the async context's token.
		/// </summary>
		public async Task RunAsync(
			AsyncExecutionContext asyncContext = null)
		{
			var cancellationToken = asyncContext?.CancellationToken
				?? default(System.Threading.CancellationToken);

			while (status == EDiligentExecutionStatus.Running)
			{
				cancellationToken.ThrowIfCancellationRequested();

				if (fibers.Count == 0)
				{
					status = EDiligentExecutionStatus.Finished;

					break;
				}

				// Tick resumes ready fibers (it polls resumptions internally).
				int spent = Tick(int.MaxValue);

				if (spent > 0)
					continue;

				// A fiber is runnable but the tick spent nothing (defensive —
				// shouldn't happen): fall through to the shared wait below
				// rather than hot-spinning.

				// All live fibers suspended (or a no-spend edge case) — wait for
				// the nearest timer (event/task resumptions arrive via the mailbox
				// in Stage 4 and complete during the same wait).
				//
				// NOTE: never `await Task.Yield()` here — Yield posts the
				// continuation to the CAPTURED synchronization context (Unity's,
				// on the editor main thread), and there is no ConfigureAwait(false)
				// for it; RunAsync would never resume when awaited from the main
				// thread. Task.Delay(...).ConfigureAwait(false) always runs on the
				// thread pool, context-free. This was the editor-freezing deadlock.
				long delayMs = 1;

				long? nextDeadline = NextTimerDeadline();

				if (nextDeadline.HasValue)
				{
					long remaining = nextDeadline.Value - clock.NowMs;

					delayMs = remaining <= 1 ? 1 : Math.Min(remaining, 50);
				}

				await Task.Delay((int)delayMs, cancellationToken)
					.ConfigureAwait(false);
			}
		}

		#endregion

		#region Internals

		private bool ExecuteOne(DiligentFiber fiber)
		{
			var code = program.Code;

			if (fiber.PC < 0 || fiber.PC >= code.Length)
			{
				FaultFiber(fiber, new DiligentRuntimeFaultException(
					$"PROGRAM COUNTER OUT OF RANGE: {fiber.PC} (code: {code.Length})",
					fiber.Id,
					fiber.PC));

				return false;
			}

			ref var instruction = ref code[fiber.PC];

			if (TraceRingEnabled)
			{
				traceFiberIds[traceWriteIndex] = fiber.Id;
				tracePcs[traceWriteIndex] = fiber.PC;
				traceOps[traceWriteIndex] = (ushort)instruction.Op;
				traceWriteIndex = (traceWriteIndex + 1) % TRACE_CAPACITY;
				traceCount++;
			}

			if (breakpointPredicate != null
				&& breakpointPredicate(this, fiber.Id, fiber.PC))
			{
				Pause();

				OnBreakpointHit?.Invoke(fiber.Id, fiber.PC);

				return false;
			}

			var handler = opcodes.Get((ushort)instruction.Op);

			if (handler == null)
			{
				FaultFiber(fiber, new DiligentRuntimeFaultException(
					$"NO HANDLER REGISTERED FOR OPCODE {instruction.Op} (0x{(ushort)instruction.Op:X4})",
					fiber.Id,
					fiber.PC,
					program.Debug?.FormatLocation(fiber.PC)));

				return false;
			}

			if (options.TraceInstructions && logger != null)
			{
				logger.Prepare(GetType(), ESeverity.VERBOSE)
					.Log($"[{fiber.Id}:{fiber.PC}] {instruction}");
			}

			EDiligentHandlerResult result;

			try
			{
				result = handler(ref instruction, executionContext);
			}
			catch (DiligentRuntimeFaultException fault)
			{
				FaultFiber(fiber, fault);

				return false;
			}
			catch (Exception exception)
			{
				FaultFiber(fiber, new DiligentRuntimeFaultException(
					$"HANDLER FOR {instruction.Op} THREW: {exception.GetType().Name}: {exception.Message}",
					fiber.Id,
					fiber.PC,
					program.Debug?.FormatLocation(fiber.PC)));

				return false;
			}

			switch (result)
			{
				case EDiligentHandlerResult.Advance:
					return fiber.State == EDiligentFiberState.Running;

				case EDiligentHandlerResult.Yield:
				case EDiligentHandlerResult.Suspend:
				case EDiligentHandlerResult.Halt:
				default:
					return false;
			}
		}

		private void FaultFiber(
			DiligentFiber fiber,
			DiligentRuntimeFaultException fault)
		{
			fiber.State = EDiligentFiberState.Dead;

			status = EDiligentExecutionStatus.Faulted;

			logger?.LogError(
				$"[DiligentVM] FIBER {fiber.Id} FAULTED AT PC {fault.PC}: {fault.Message}");

			OnFault?.Invoke(fault);
		}

		/// <summary>Deterministic round-robin: ascending ids, wrap-around,
		/// resuming after the last-served fiber.</summary>
		private DiligentFiber NextRunnableFiber()
		{
			int count = fibers.Count;

			for (int n = 0; n < count; n++)
			{
				roundRobinIndex = (roundRobinIndex + 1) % count;

				var fiber = fibers[roundRobinIndex];

				if (fiber.State == EDiligentFiberState.Running)
					return fiber;
			}

			return null;
		}

		private DiligentFiber FindRunnableFiber()
		{
			for (int i = 0; i < fibers.Count; i++)
			{
				if (fibers[i].State == EDiligentFiberState.Running)
					return fibers[i];
			}

			return null;
		}

		private void ResumeReadyFibers()
		{
			for (int i = 0; i < fibers.Count; i++)
			{
				var fiber = fibers[i];

				var resumption = fiber.Resumption;

				if (resumption == null)
					continue;

				if (!resumption.Poll(clock, fiber))
					continue;

				executionContext.Fiber = fiber;

				try
				{
					resumption.Complete(fiber, executionContext);
				}
				catch (DiligentRuntimeFaultException fault)
				{
					FaultFiber(fiber, fault);

					return;
				}
				catch (Exception exception)
				{
					FaultFiber(fiber, new DiligentRuntimeFaultException(
						$"RESUMPTION THREW: {exception.GetType().Name}: {exception.Message}",
						fiber.Id,
						fiber.PC,
						program?.Debug?.FormatLocation(fiber.PC)));

					return;
				}

				fiber.ResumeFromSuspension();
			}
		}

		/// <summary>Last-completed fiber exit values by fiber id (slot 0 at
		/// death) — lets `await someFiber` return the fiber's result. Bounded
		/// by fiber count; entries for long-dead fibers are harmless.</summary>
		private readonly Dictionary<int, DiligentValue> fiberExitValues =
			new Dictionary<int, DiligentValue>();

		public bool TryGetFiberExitValue(int fiberId, out DiligentValue value)
			=> fiberExitValues.TryGetValue(fiberId, out value);

		private void SweepDeadFibers()
		{
			for (int i = fibers.Count - 1; i >= 0; i--)
			{
				var fiber = fibers[i];

				if (fiber.State == EDiligentFiberState.Dead)
				{
					{
						var deadSlots = fiber.CurrentSlots;

						if (deadSlots != null && deadSlots.Length > 0)
							fiberExitValues[fiber.Id] = deadSlots[0];
					}

					if (i == 0) // the main fiber's final state is the process result
					{
						var slots = fiber.CurrentSlots;

						if (slots != null && slots.Length > 0)
						{
							ExitCode = slots[0];

							if (mainFiberExitFrame == null
								|| mainFiberExitFrame.Length < slots.Length)
							{
								mainFiberExitFrame = new DiligentValue[slots.Length];
							}

							Array.Copy(slots, mainFiberExitFrame, slots.Length);

							MainFiberExitFrameLength = slots.Length;
						}
						else
						{
							ExitCode = DiligentValue.Null;
						}
					}

					fiber.Clear();

					fiber.ReleasePooledArrays();

					fibers.RemoveAt(i);
				}
			}
		}

		private void ReleaseAllFibers()
		{
			for (int i = 0; i < fibers.Count; i++)
			{
				fibers[i].Clear();

				fibers[i].ReleasePooledArrays();
			}

			fibers.Clear();
		}

		#region Debug snapshot & trace

		/// <summary>Snapshot all fibers (state, PC, disassembled instruction,
		/// source location). Allocates — debug/inspection use only.</summary>
		public DiligentFiberSnapshot[] SnapshotFibers()
		{
			lock (TickSyncRoot)
			{
				var result = new DiligentFiberSnapshot[fibers.Count];

				var code = program?.Code;

				for (int i = 0; i < fibers.Count; i++)
				{
					var fiber = fibers[i];

					string instruction = null;

					if (code != null && fiber.PC >= 0 && fiber.PC < code.Length)
						instruction = code[fiber.PC].ToString();

					result[i] = new DiligentFiberSnapshot(
						fiber.Id,
						fiber.State,
						fiber.PC,
						instruction,
						program?.Debug?.FormatLocation(fiber.PC),
						fiber.FrameCount);
				}

				return result;
			}
		}

		/// <summary>Copy a fiber's current frame slots (debug/inspection only).</summary>
		public DiligentValue[] SnapshotFiberSlots(int fiberId)
		{
			lock (TickSyncRoot)
			{
				if (!TryGetFiber(fiberId, out var fiber) || fiber.CurrentSlots == null)
					return null;

				var slots = fiber.CurrentSlots;

				var copy = new DiligentValue[fiber.CurrentFrame.SlotCount];

				Array.Copy(slots, copy, copy.Length);

				return copy;
			}
		}

		/// <summary>Format the trace ring (most recent last). Allocates —
		/// debug/inspection use only.</summary>
		public string[] GetTrace(int count)
		{
			int available = Math.Min(traceCount, TRACE_CAPACITY);

			count = Math.Min(count, available);

			var result = new string[count];

			for (int i = 0; i < count; i++)
			{
				int index = (traceWriteIndex - count + i + TRACE_CAPACITY) % TRACE_CAPACITY;

				result[i] =
					$"fiber {traceFiberIds[index]} : pc {tracePcs[index]} : " +
					Bytecode.DiligentMnemonics.ToMnemonic((EDiligentOpcode)traceOps[index]);
			}

			return result;
		}

		#endregion

		private long? NextTimerDeadline()
		{
			long? min = null;

			for (int i = 0; i < fibers.Count; i++)
			{
				if (fibers[i].Resumption is DiligentTimerResumption timer)
				{
					min = !min.HasValue
						? timer.DeadlineMs
						: Math.Min(min.Value, timer.DeadlineMs);
				}
			}

			return min;
		}

		#endregion
	}
}
