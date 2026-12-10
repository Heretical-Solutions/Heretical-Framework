using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time.TimerManagers
{
	/// <summary>
	/// A handle to a pooled timer allocated by an <see cref="ITimerManager"/>.
	/// While the timer runs (STARTED), the handle keeps it attached to the manager's
	/// time updater; on finish or abort it detaches it.
	/// </summary>
	public interface ITimerHandle
	{
		IFloatTimer Timer { get; }

		ITimerManager Owner { get; }

		/// <summary>
		/// False after the handle has been freed. Using a stale handle is an error.
		/// </summary>
		bool IsValid { get; }

		/// <summary>
		/// Convenience for <see cref="ITimerManager.FreeTimer"/> on the owner.
		/// </summary>
		void Free();
	}
}
