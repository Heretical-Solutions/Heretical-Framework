namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Internal concurrent-handshake contract implemented by concurrent
	/// publishers. Methods are called by concurrent subscriptions with the
	/// subscription's lock already held (strict lock ordering:
	/// subscription → publisher). Not a part of the public API.
	/// </summary>
	/// <typeparam name="TSubscription">Concrete concurrent subscription type.</typeparam>
	internal interface IConcurrentSubscribable<TSubscription>
		: ISubscribable
		where TSubscription : ISubscription
	{
		/// <summary>
		/// Pushes the subscription into the bag and attaches it.
		/// Takes the publisher lock internally.
		/// </summary>
		bool SubscribeFromSubscription(
			TSubscription subscription);

		/// <summary>
		/// Pops the subscription from the bag and detaches it.
		/// Takes the publisher lock internally.
		/// </summary>
		bool UnsubscribeFromSubscription(
			TSubscription subscription);
	}
}
