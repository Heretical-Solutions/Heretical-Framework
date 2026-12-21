using HereticalSolutions.Synchronization.Time;

namespace HereticalSolutions.Synchronization.Unity
{
	/// <summary>
	/// Exposes the six root synchronization updaters pumped by Unity's update loops:
	/// a tick updater and a float-delta time updater per FixedUpdate / Update /
	/// LateUpdate phase. Roots use unscaled deltas; scaled or pausable time domains
	/// are built as child updaters subscribed to these roots.
	/// </summary>
	public interface ISynchronizationManager
	{
		ITickUpdater FixedUpdateTick { get; }

		ITimeUpdater FixedUpdateTimer { get; }

		ITickUpdater UpdateTick { get; }

		ITimeUpdater UpdateTimer { get; }

		ITickUpdater LateUpdateTick { get; }

		ITimeUpdater LateUpdateTimer { get; }
	}
}
