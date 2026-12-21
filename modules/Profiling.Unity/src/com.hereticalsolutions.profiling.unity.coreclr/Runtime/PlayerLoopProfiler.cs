using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.LowLevel;

namespace HereticalSolutions.Profiling.Unity
{
	/// <summary>
	/// Opt-in PlayerLoop instrumentation. Wraps Unity's core loop phases with
	/// profiling markers. Unlike V1's <c>GlobalUnityProfiler</c>, this is NOT
	/// auto-activated — the user must explicitly call <see cref="InstrumentAll"/>
	/// or <see cref="InstrumentPhase{T}"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Instrumentation inserts a begin/end marker pair around each wrapped
	/// subsystem's update delegate. The original delegate is preserved and
	/// invoked between the marker calls.
	/// </para>
	/// <para>
	/// To remove instrumentation, call <see cref="Restore"/>. This restores
	/// the original player loop captured at instrumentation time.
	/// </para>
	/// <para>
	/// If V1's <c>GlobalUnityProfiler</c> has already instrumented the loop,
	/// this class skips V1 wrapper entries to avoid double-instrumentation.
	/// </para>
	/// </remarks>
	public sealed class PlayerLoopProfiler
	{
		private readonly IProfilerSession session;
		private PlayerLoopSystem originalLoop;
		private bool isInstrumented;
		private readonly List<string> instrumentedPhases;

		/// <summary>
		/// Initializes a new PlayerLoop profiler attached to the given session.
		/// </summary>
		public PlayerLoopProfiler(
			IProfilerSession session)
		{
			this.session = session ?? throw new ArgumentNullException(nameof(session));
			instrumentedPhases = new List<string>();
			isInstrumented = false;
		}

		/// <summary>
		/// Whether any phases are currently instrumented.
		/// </summary>
		public bool IsInstrumented => isInstrumented;

		/// <summary>
		/// Names of currently instrumented phases.
		/// </summary>
		public IReadOnlyList<string> InstrumentedPhases => instrumentedPhases;

		/// <summary>
		/// Instruments a specific PlayerLoop phase by type.
		/// </summary>
		/// <typeparam name="T">
		/// The PlayerLoop phase type (e.g. <c>UnityEngine.PlayerLoop.FixedUpdate</c>).
		/// </typeparam>
		public void InstrumentPhase<T>()
		{
			InstrumentPhase(typeof(T));
		}

		/// <summary>
		/// Instruments a specific PlayerLoop phase by type.
		/// </summary>
		public void InstrumentPhase(
			Type phaseType)
		{
			if (!isInstrumented)
			{
				originalLoop = PlayerLoop.GetCurrentPlayerLoop();
			}

			var currentLoop = PlayerLoop.GetCurrentPlayerLoop();

			if (WrapPhaseRecursive(ref currentLoop, phaseType))
			{
				PlayerLoop.SetPlayerLoop(currentLoop);
				isInstrumented = true;

				string phaseName = phaseType.Name;
				if (!instrumentedPhases.Contains(phaseName))
					instrumentedPhases.Add(phaseName);
			}
		}

		/// <summary>
		/// Instruments all top-level PlayerLoop phases.
		/// </summary>
		public void InstrumentAll()
		{
			if (!isInstrumented)
			{
				originalLoop = PlayerLoop.GetCurrentPlayerLoop();
			}

			var currentLoop = PlayerLoop.GetCurrentPlayerLoop();

			WrapAllRecursive(ref currentLoop, "(Unity)");

			PlayerLoop.SetPlayerLoop(currentLoop);
			isInstrumented = true;
		}

		/// <summary>
		/// Instruments the core PlayerLoop phases that are useful for a
		/// top-level frame breakdown: <c>FixedUpdate</c>, <c>Update</c>,
		/// <c>PreLateUpdate</c> and <c>PostLateUpdate</c>. This is the default
		/// set activated by <see cref="Unity.ProfilingBootstrap"/> so that
		/// profilers receive meaningful zones without any user code.
		/// </summary>
		public void InstrumentCorePhases()
		{
			InstrumentPhaseByName("FixedUpdate");
			InstrumentPhaseByName("Update");
			InstrumentPhaseByName("PreLateUpdate");
			InstrumentPhaseByName("PostLateUpdate");
		}

		/// <summary>
		/// Instruments a PlayerLoop phase by its simple type name (resolved
		/// from <c>UnityEngine.PlayerLoop</c>). Silently does nothing when the
		/// phase does not exist in the current Unity version.
		/// </summary>
		public void InstrumentPhaseByName(
			string phaseName)
		{
			var phaseType = typeof(PlayerLoopSystem).Assembly.GetType(
				"UnityEngine.PlayerLoop." + phaseName);

			if (phaseType != null)
				InstrumentPhase(phaseType);
		}

		/// <summary>
		/// Removes all instrumentation and restores the original player loop.
		/// </summary>
		public void Restore()
		{
			if (!isInstrumented)
				return;

			PlayerLoop.SetPlayerLoop(originalLoop);
			isInstrumented = false;
			instrumentedPhases.Clear();
		}

		/// <summary>
		/// Returns true if the entry is a V1 GlobalUnityProfiler wrapper
		/// (identified by type == typeof(Profiling.ProfilingMarker)).
		/// </summary>
		private static bool IsV1WrapperEntry(
			PlayerLoopSystem entry)
		{
			// V1 GlobalUnityProfiler sets type = typeof(Profiling.ProfilingMarker)
			// on its wrapper entries. We skip these to avoid wrapping wrappers.
			if (entry.type == null)
				return false;

			return entry.type.FullName ==
				"HereticalSolutions.Profiling.ProfilingMarker";
		}

		/// <summary>
		/// Returns true if the entry is a V2 wrapper entry
		/// (identified by type == typeof(PlayerLoopProfiler)).
		/// </summary>
		private static bool IsV2WrapperEntry(
			PlayerLoopSystem entry)
		{
			if (entry.type == null)
				return false;

			return entry.type.FullName ==
				"HereticalSolutions.Profiling.Unity.PlayerLoopProfiler";
		}

		private bool WrapPhaseRecursive(
			ref PlayerLoopSystem system,
			Type targetType)
		{
			if (system.subSystemList == null)
				return false;

			bool found = false;

			for (int i = 0; i < system.subSystemList.Length; i++)
			{
				var subSystem = system.subSystemList[i];

				// Skip V1 and V2 wrapper entries
				if (IsV1WrapperEntry(subSystem) || IsV2WrapperEntry(subSystem))
					continue;

				if (subSystem.type == targetType)
				{
					var marker = session.GetOrCreateMarker(
						$"(PlayerLoop) {targetType.Name}",
						"PlayerLoop");

					var originalDelegate = subSystem.updateDelegate;

					system.subSystemList[i] = new PlayerLoopSystem
					{
						type = subSystem.type,
						subSystemList = subSystem.subSystemList,
						updateDelegate = () =>
						{
							using (marker.Begin())
							{
								originalDelegate?.Invoke();
							}
						},
						loopConditionFunction = subSystem.loopConditionFunction,
					};

					found = true;
				}
				else if (subSystem.subSystemList != null)
				{
					var child = subSystem;

					if (WrapPhaseRecursive(ref child, targetType))
					{
						system.subSystemList[i] = child;
						found = true;
					}
				}
			}

			return found;
		}

		private void WrapAllRecursive(
			ref PlayerLoopSystem system,
			string prefix)
		{
			if (system.subSystemList == null)
				return;

			for (int i = 0; i < system.subSystemList.Length; i++)
			{
				var subSystem = system.subSystemList[i];

				// Skip V1 and V2 wrapper entries
				if (IsV1WrapperEntry(subSystem) || IsV2WrapperEntry(subSystem))
					continue;

				// Skip the ProfilingBootstrap itself
				if (subSystem.type != null
					&& subSystem.type.FullName ==
						"HereticalSolutions.Profiling.Unity.ProfilingBootstrap")
				{
					continue;
				}

				if (subSystem.type != null && subSystem.updateDelegate != null)
				{
					string markerName = $"{prefix} {subSystem.type.Name}";

					var marker = session.GetOrCreateMarker(
						markerName,
						"PlayerLoop");

					var originalDelegate = subSystem.updateDelegate;

					system.subSystemList[i] = new PlayerLoopSystem
					{
						type = subSystem.type,
						subSystemList = subSystem.subSystemList,
						updateDelegate = () =>
						{
							using (marker.Begin())
							{
								originalDelegate();
							}
						},
						loopConditionFunction = subSystem.loopConditionFunction,
					};

					if (!instrumentedPhases.Contains(subSystem.type.Name))
						instrumentedPhases.Add(subSystem.type.Name);
				}

				if (subSystem.subSystemList != null)
				{
					var child = system.subSystemList[i];
					WrapAllRecursive(ref child, prefix);
					system.subSystemList[i] = child;
				}
			}
		}
	}
}
