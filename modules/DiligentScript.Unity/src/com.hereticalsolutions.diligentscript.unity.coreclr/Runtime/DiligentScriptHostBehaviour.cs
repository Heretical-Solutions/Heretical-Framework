using System;

using UnityEngine;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using HereticalSolutions.DiligentScript.Lang;
using HereticalSolutions.DiligentScript.VM;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DiligentScript.Unity
{
	/// <summary>
	/// Hosts one DiligentVM process on a GameObject: compiles DiligentLang
	/// source (or loads a .dsbc listing), pumps the process every Update with
	/// a configurable instruction budget, and surfaces faults/logs through the
	/// framework's logger. This is the Unity-facing runtime glue (Stage 9).
	///
	/// Binding model: assign <see cref="bindingsAsset"/> (a
	/// <see cref="DiligentBindingsAsset"/>) to define which host
	/// methods/variables/events the script may touch; the script only sees
	/// what's explicitly bound.
	/// </summary>
	[AddComponentMenu("DiligentScript/Script Host")]
	public class DiligentScriptHostBehaviour : MonoBehaviour
	{
		[Header("Program (one source form)")]
		[Tooltip("DiligentLang source (.ds) — compiled on Start")]
		[SerializeField]
		private TextAsset langSource;

		[Tooltip("DiligentBytecode listing (.dsbc) — assembled on Start")]
		[SerializeField]
		private TextAsset bytecodeListing;

		[Header("Bindings")]
		[SerializeField]
		private DiligentBindingsAsset bindingsAsset;

		[Header("Execution")]
		[Tooltip("Instructions the process may execute per Update tick")]
		[SerializeField]
		private int instructionsPerTick = 1000;

		[SerializeField]
		private bool startOnAwake = true;

		[SerializeField]
		private bool runInFixedUpdate = false;

		private DiligentHost host;

		private DiligentStackMachine process;

		private DiligentHostBinder binder;

		private ILogger logger;

		public DiligentStackMachine Process => process;

		public event Action<DiligentRuntimeFaultException> OnFault;

		public event Action OnFinished;

		private void Awake()
		{
			logger = LoggerFactoryUnity.BuildStaticLogger();

			binder = new DiligentHostBinder();

			if (bindingsAsset != null)
				bindingsAsset.Apply(binder);

			var opcodeTable = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(opcodeTable);

			opcodeTable.Freeze();

			host = new DiligentHost(
				opcodeTable,
				logger: logger,
				bindings: binder.BuildTable(),
				typeRegistry: binder.TypeRegistry);

			process = host.CreateProcess();

			process.OnFault += HandleFault;

			if (startOnAwake)
				StartProgram();
		}

		public void StartProgram()
		{
			var program = LoadProgram();

			if (program == null)
				return;

			process.LoadProgram(program);
		}

		private DiligentProgram LoadProgram()
		{
			if (langSource != null)
			{
				var compiler = new DiligentLangCompiler(binder.Manifest);

				var result = compiler.Compile(langSource.text, langSource.name);

				if (!result.Success)
				{
					logger.LogError(
						$"[DiligentScript] COMPILE FAILED in '{langSource.name}':\n  " +
						string.Join("\n  ", Array.ConvertAll(result.Errors, e => e.ToString())));

					return null;
				}

				return result.Program;
			}

			if (bytecodeListing != null)
			{
				var result = DiligentScript.Bytecode.DiligentAssembler.Assemble(bytecodeListing.text);

				if (!result.Success)
				{
					logger.LogError(
						$"[DiligentScript] ASSEMBLY FAILED in '{bytecodeListing.name}':\n  " +
						string.Join("\n  ", result.Errors));

					return null;
				}

				return result.Program;
			}

			return null;
		}

		private void Update()
		{
			if (!runInFixedUpdate)
				Tick();
		}

		private void FixedUpdate()
		{
			if (runInFixedUpdate)
				Tick();
		}

		private void Tick()
		{
			if (process == null)
				return;

			if (process.Status != EDiligentExecutionStatus.Running)
				return;

			bool wasRunning = process.Status == EDiligentExecutionStatus.Running;

			process.Tick(instructionsPerTick);

			if (wasRunning
				&& (process.Status == EDiligentExecutionStatus.Finished
					|| process.Status == EDiligentExecutionStatus.Faulted))
			{
				OnFinished?.Invoke();
			}
		}

		private void HandleFault(DiligentRuntimeFaultException fault)
		{
			logger.LogError(
				$"[DiligentScript] PROCESS FAULTED: {fault.Message}");

			OnFault?.Invoke(fault);
		}

		private void OnDestroy()
		{
			if (process != null)
			{
				process.OnFault -= HandleFault;

				process.Stop();

				host?.DestroyProcess(process.Handle);
			}
		}

		/// <summary>Public API: bind additional host members at runtime
		/// (call before Start, e.g. from another component's Awake).</summary>
		public DiligentHostBinder Binder => binder;

		/// <summary>Public API: raise a bound event by name (fire-and-forget,
		/// thread-safe).</summary>
		public void RaiseEvent(string eventName, params DiligentValue[] payload)
		{
			if (!binder.Manifest.TryGetEvent(eventName, out var entry))
			{
				logger.LogWarning($"[DiligentScript] NO BOUND EVENT '{eventName}'");

				return;
			}

			var binding = binder.GetEvent(entry.Id);

			DiligentEventPayload p = payload.Length == 0
				? DiligentEventPayload.Empty
				: payload.Length == 1
					? DiligentEventPayload.Of(payload[0])
					: payload.Length == 2
						? DiligentEventPayload.Of(payload[0], payload[1])
						: DiligentEventPayload.Of(payload[0], payload[1], payload[2]);

			binding.Raise(p);
		}
	}
}
