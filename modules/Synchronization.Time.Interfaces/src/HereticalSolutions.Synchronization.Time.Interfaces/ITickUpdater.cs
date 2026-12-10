using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// A node in the synchronization distribution tree driven by plain pulses
	/// (no delta value): applies toggle gating, drives an accumulator tick timer,
	/// and rebroadcasts to subscribers.
	/// </summary>
	public interface ITickUpdater
		: ISynchronizationProvider,
		  ISynchronizable,
		  ISynchronizationSubscriber
	{
		TickUpdaterDescriptor Descriptor { get; }

		/// <summary>
		/// An accumulate-mode timer tracking the total number of pulses that passed
		/// through this updater.
		/// </summary>
		ITickTimer Accumulator { get; }
	}
}
