namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async publisher as a subscription provider for single-argument
	/// subscriptions.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public interface IAsyncSubscribableSingleArg<T1>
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
			IAsyncSubscriptionSingleArg<T1> subscription);

		/// <summary>
		/// Detaches the given subscription from this publisher.
		/// </summary>
		/// <returns>
		/// False if the subscription is not active or is attached to a
		/// different publisher.
		/// </returns>
		bool Unsubscribe(
			IAsyncSubscriptionSingleArg<T1> subscription);

		/// <summary>
		/// Enumerates the currently attached subscriptions.
		/// Struct enumerator — no allocation. Do not mutate the subscription
		/// set while enumerating.
		/// </summary>
		LinkedListEnumerable<IAsyncSubscriptionSingleArg<T1>> AllSubscriptions { get; }
	}
}
