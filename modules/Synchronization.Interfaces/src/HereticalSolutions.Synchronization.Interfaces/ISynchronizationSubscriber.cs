using HereticalSolutions.Delegates;

namespace HereticalSolutions.Synchronization
{
	/// <summary>
	/// Carries a reusable <see cref="ISubscription"/> so that a synchronization
	/// provider can subscribe this object without allocating per event.
	/// </summary>
	public interface ISynchronizationSubscriber
	{
		ISubscription SynchronizationSubscription { get; }
	}
}
