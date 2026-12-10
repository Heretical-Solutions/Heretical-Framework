namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Internal concurrent-handshake contract implemented by concurrent
	/// subscriptions. Every method takes the subscription lock first and only
	/// then lets the publisher take its own lock (strict lock ordering:
	/// subscription → publisher). Not a part of the public API.
	/// </summary>
	/// <typeparam name="TSubscription">Concrete concurrent subscription type.</typeparam>
	internal interface IConcurrentSubscription<TSubscription>
		where TSubscription : ISubscription
	{
		/// <summary>
		/// Validates and attaches this subscription to the given publisher.
		/// </summary>
		bool AttachTo(
			IConcurrentSubscribable<TSubscription> publisher);

		/// <summary>
		/// Validates and detaches this subscription from the given publisher.
		/// </summary>
		bool DetachFrom(
			IConcurrentSubscribable<TSubscription> publisher);

		/// <summary>
		/// Detaches this subscription's state after the publisher has drained
		/// its bag (<see cref="ISubscribable.UnsubscribeAll"/>). Takes only
		/// the subscription lock.
		/// </summary>
		void DetachFromUnsubscribeAll(
			IConcurrentSubscribable<TSubscription> publisher);
	}
}
