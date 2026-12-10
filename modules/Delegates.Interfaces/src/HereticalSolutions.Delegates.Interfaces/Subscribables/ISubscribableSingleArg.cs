namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Publisher as a subscription provider for single-argument subscriptions.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public interface ISubscribableSingleArg<T1>
		: ISubscribable
	{
		/// <summary>
		/// Attaches the given subscription to this publisher.
		/// </summary>
		/// <param name="subscription">Subscription to attach.</param>
		/// <returns>
		/// False if the subscription is invalid, already active, or still
		/// attached to another publisher.
		/// </returns>
		bool Subscribe(
			ISubscriptionSingleArg<T1> subscription);

		/// <summary>
		/// Detaches the given subscription from this publisher.
		/// </summary>
		/// <param name="subscription">Subscription to detach.</param>
		/// <returns>
		/// False if the subscription is not active or is attached to a
		/// different publisher.
		/// </returns>
		bool Unsubscribe(
			ISubscriptionSingleArg<T1> subscription);

		/// <summary>
		/// Enumerates the currently attached subscriptions.
		/// Struct enumerator — no allocation. Do not mutate the subscription
		/// set (subscribe/unsubscribe/UnsubscribeAll) while enumerating.
		/// </summary>
		LinkedListEnumerable<ISubscriptionSingleArg<T1>> AllSubscriptions { get; }
	}
}
