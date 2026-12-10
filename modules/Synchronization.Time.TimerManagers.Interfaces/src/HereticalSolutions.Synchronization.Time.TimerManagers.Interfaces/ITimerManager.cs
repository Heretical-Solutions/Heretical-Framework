using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time.TimerManagers
{
	/// <summary>
	/// Manages a pool of float timers attached to a dedicated (or externally
	/// supplied) time updater. Allocated timers attach to the updater on start and
	/// detach on finish or abort; freeing returns them to the pool fully reset.
	/// </summary>
	public interface ITimerManager
	{
		string ID { get; }

		ITimeUpdater TimeUpdater { get; }

		/// <summary>
		/// Allocates a reset pooled timer. The pool grows on demand — never fails.
		/// Attach/detach subscriptions are wired by the returned handle:
		/// start the timer to attach it to the manager's updater.
		/// </summary>
		ITimerHandle AllocateTimer();

		/// <summary>
		/// Frees a handle allocated by this manager: detaches the timer if still
		/// attached, resets it, and returns timer and handle to their pools.
		/// </summary>
		/// <exception cref="System.ArgumentException">
		/// Thrown on null, stale, or foreign handles.
		/// </exception>
		void FreeTimer(
			ITimerHandle handle);
	}
}
