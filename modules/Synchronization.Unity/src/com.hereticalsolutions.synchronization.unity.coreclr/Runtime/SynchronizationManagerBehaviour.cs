using System;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Synchronization.Time;
using HereticalSolutions.Synchronization.Time.Factories;
using UnityEngine;

namespace HereticalSolutions.Synchronization.Unity
{
	/// <summary>
	/// Pumps the six root synchronization updaters from Unity's update loops with
	/// unscaled deltas (<see cref="Time.fixedUnscaledDeltaTime"/> for FixedUpdate,
	/// <see cref="Time.unscaledDeltaTime"/> for Update/LateUpdate).
	/// </summary>
	/// <remarks>
	/// Roots are deliberately unscaled and non-togglable: scaled, pausable or
	/// fixed-step time domains (game logic, rendering, UI...) are built as child
	/// updaters via <see cref="TimeUpdaterFactory"/> and subscribed to these roots,
	/// so each domain can be slowed or gated independently.
	/// <see cref="Initialize"/> is idempotent; pumping before initialization logs an
	/// error once instead of throwing.
	/// </remarks>
	public class SynchronizationManagerBehaviour
		: MonoBehaviour,
		  ISynchronizationManager,
		  ICleanuppable,
		  IDisposable
	{
		private ITickUpdater fixedUpdateTick;

		private ITimeUpdater fixedUpdateTimer;

		private ITickUpdater updateTick;

		private ITimeUpdater updateTimer;

		private ITickUpdater lateUpdateTick;

		private ITimeUpdater lateUpdateTimer;

		private bool warnedAboutUninitializedPump;

		public bool IsInitialized { get; private set; }

		/// <summary>
		/// Builds the six root updaters. Idempotent — subsequent calls log a warning
		/// and do nothing.
		/// </summary>
		public void Initialize(
			TimeUpdaterFactory timeUpdaterFactory)
		{
			if (IsInitialized)
			{
				Debug.LogWarning(
					$"[{nameof(SynchronizationManagerBehaviour)}] ALREADY INITIALIZED — IGNORING REPEATED INITIALIZE CALL");

				return;
			}

			fixedUpdateTick = timeUpdaterFactory
				.BuildTickUpdater(
					"Fixed update tick",
					togglable: false,
					active: true);

			fixedUpdateTimer = timeUpdaterFactory
				.BuildTimeUpdater(
					"Fixed update timer",
					togglable: false,
					active: true,
					scalable: false,
					hasFixedDelta: false,
					canHaveNegativeDelta: false);

			updateTick = timeUpdaterFactory
				.BuildTickUpdater(
					"Update tick",
					togglable: false,
					active: true);

			updateTimer = timeUpdaterFactory
				.BuildTimeUpdater(
					"Update timer",
					togglable: false,
					active: true,
					scalable: false,
					hasFixedDelta: false,
					canHaveNegativeDelta: false);

			lateUpdateTick = timeUpdaterFactory
				.BuildTickUpdater(
					"Late update tick",
					togglable: false,
					active: true);

			lateUpdateTimer = timeUpdaterFactory
				.BuildTimeUpdater(
					"Late update timer",
					togglable: false,
					active: true,
					scalable: false,
					hasFixedDelta: false,
					canHaveNegativeDelta: false);

			IsInitialized = true;

			warnedAboutUninitializedPump = false;
		}

		#region ISynchronizationManager

		public ITickUpdater FixedUpdateTick => fixedUpdateTick;

		public ITimeUpdater FixedUpdateTimer => fixedUpdateTimer;

		public ITickUpdater UpdateTick => updateTick;

		public ITimeUpdater UpdateTimer => updateTimer;

		public ITickUpdater LateUpdateTick => lateUpdateTick;

		public ITimeUpdater LateUpdateTimer => lateUpdateTimer;

		#endregion

		private void FixedUpdate()
		{
			if (!ValidateInitialized())
			{
				return;
			}

			fixedUpdateTick.Synchronize();

			fixedUpdateTimer.Synchronize(
				UnityEngine
					.Time
					.fixedUnscaledDeltaTime);
		}

		private void Update()
		{
			if (!ValidateInitialized())
			{
				return;
			}

			updateTick.Synchronize();

			updateTimer.Synchronize(
				UnityEngine
					.Time
					.unscaledDeltaTime);
		}

		private void LateUpdate()
		{
			if (!ValidateInitialized())
			{
				return;
			}

			lateUpdateTick.Synchronize();

			lateUpdateTimer.Synchronize(
				UnityEngine
					.Time
					.unscaledDeltaTime);
		}

		private bool ValidateInitialized()
		{
			if (IsInitialized)
			{
				return true;
			}

			if (!warnedAboutUninitializedPump)
			{
				warnedAboutUninitializedPump = true;

				Debug.LogError(
					$"[{nameof(SynchronizationManagerBehaviour)}] PUMPED BEFORE INITIALIZE — CALL Initialize(TimeUpdaterFactory) FIRST");
			}

			return false;
		}

		#region ICleanUppable

		public void Cleanup()
		{
			if (fixedUpdateTick is ICleanuppable)
			{
				(fixedUpdateTick as ICleanuppable).Cleanup();
			}

			if (fixedUpdateTimer is ICleanuppable)
			{
				(fixedUpdateTimer as ICleanuppable).Cleanup();
			}

			if (updateTick is ICleanuppable)
			{
				(updateTick as ICleanuppable).Cleanup();
			}

			if (updateTimer is ICleanuppable)
			{
				(updateTimer as ICleanuppable).Cleanup();
			}

			if (lateUpdateTick is ICleanuppable)
			{
				(lateUpdateTick as ICleanuppable).Cleanup();
			}

			if (lateUpdateTimer is ICleanuppable)
			{
				(lateUpdateTimer as ICleanuppable).Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			if (fixedUpdateTick is IDisposable)
			{
				(fixedUpdateTick as IDisposable).Dispose();
			}

			if (fixedUpdateTimer is IDisposable)
			{
				(fixedUpdateTimer as IDisposable).Dispose();
			}

			if (updateTick is IDisposable)
			{
				(updateTick as IDisposable).Dispose();
			}

			if (updateTimer is IDisposable)
			{
				(updateTimer as IDisposable).Dispose();
			}

			if (lateUpdateTick is IDisposable)
			{
				(lateUpdateTick as IDisposable).Dispose();
			}

			if (lateUpdateTimer is IDisposable)
			{
				(lateUpdateTimer as IDisposable).Dispose();
			}
		}

		#endregion

		private void OnDestroy()
		{
			Cleanup();

			Dispose();
		}
	}
}
