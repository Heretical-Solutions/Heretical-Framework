using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// A node in the time distribution tree: receives float deltas (e.g. from a Unity
	/// update loop or a parent updater), applies toggle/scale/negative-clamp/epsilon
	/// gating, optionally quantizes into fixed-size steps with a per-sync emission
	/// cap, drives an accumulator timer, and rebroadcasts to subscribers.
	/// </summary>
	public interface ITimeUpdater
		: ISynchronizationWithDeltaProvider<float>,
		  ISynchronizableWithDelta<float>,
		  ISynchronizationSubscriber
	{
		TimeUpdaterDescriptor Descriptor { get; }

		/// <summary>
		/// An accumulate-mode timer tracking the total scaled time that passed
		/// through this updater.
		/// </summary>
		IFloatTimer Accumulator { get; }
	}
}
