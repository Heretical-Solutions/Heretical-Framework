namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer driven by float delta values (seconds). Subscribable to float-delta
	/// synchronization providers (e.g. time updaters).
	/// </summary>
	public interface IFloatTimer
		: IValueTimer<float>,
		  ISynchronizableWithDelta<float>,
		  ISynchronizationSubscriber
	{
	}
}
