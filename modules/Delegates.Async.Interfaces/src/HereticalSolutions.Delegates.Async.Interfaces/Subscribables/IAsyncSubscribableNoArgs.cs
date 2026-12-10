namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async publisher as a subscription provider for parameterless
	/// subscriptions.
	/// </summary>
	public interface IAsyncSubscribableNoArgs
		: ISubscribable
	{
		/// <summary>
		/// Attaches the given subscription to this publisher.
		/// </summary>
		/// <returns>
		/// False if the subscription is invalid, already active, or still
		/// attached to another publisher.
		/// </returns>
		bool Subscribe(
			IAsyncSubscriptionNoArgs subscription);

		/// <summary>
		/// Detaches the given subscription from this publisher.
		/// </summary>
		/// <returns>
		/// False if the subscription is not active or is attached to a
		/// different publisher.
		/// </returns>
		bool Unsubscribe(
			IAsyncSubscriptionNoArgs subscription);

		/// <summary>
		/// Enumerates the currently attached subscriptions.
		/// Struct enumerator — no allocation. Do not mutate the subscription
		/// set while enumerating.
		/// </summary>
		LinkedListEnumerable<IAsyncSubscriptionNoArgs> AllSubscriptions { get; }
	}
}
