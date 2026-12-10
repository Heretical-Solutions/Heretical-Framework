namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async publisher as a subscription provider for two-argument
	/// subscriptions.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	public interface IAsyncSubscribableTwoArgs<T1, T2>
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
			IAsyncSubscriptionTwoArgs<T1, T2> subscription);

		/// <summary>
		/// Detaches the given subscription from this publisher.
		/// </summary>
		/// <returns>
		/// False if the subscription is not active or is attached to a
		/// different publisher.
		/// </returns>
		bool Unsubscribe(
			IAsyncSubscriptionTwoArgs<T1, T2> subscription);

		/// <summary>
		/// Enumerates the currently attached subscriptions.
		/// Struct enumerator — no allocation. Do not mutate the subscription
		/// set while enumerating.
		/// </summary>
		LinkedListEnumerable<IAsyncSubscriptionTwoArgs<T1, T2>> AllSubscriptions { get; }
	}
}
