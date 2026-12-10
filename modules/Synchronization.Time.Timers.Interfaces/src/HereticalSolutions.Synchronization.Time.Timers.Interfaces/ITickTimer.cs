namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer driven by discrete ticks (each synchronization pulse advances it by one).
	/// Subscribable to no-arg synchronization providers (e.g. tick updaters).
	/// </summary>
	public interface ITickTimer
		: IValueTimer<uint>,
		  ISynchronizable,
		  ISynchronizationSubscriber
	{
		/// <summary>
		/// Alias of <see cref="IValueTimer{TValue}.TimeElapsed"/> in ticks.
		/// </summary>
		uint TicksElapsed { get; }
	}
}
