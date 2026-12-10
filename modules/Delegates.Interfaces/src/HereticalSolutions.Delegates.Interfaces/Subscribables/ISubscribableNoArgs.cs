namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Publisher as a subscription provider for parameterless subscriptions.
	/// </summary>
	public interface ISubscribableNoArgs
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
			ISubscriptionNoArgs subscription);

		/// <summary>
		/// Detaches the given subscription from this publisher.
		/// </summary>
		/// <param name="subscription">Subscription to detach.</param>
		/// <returns>
		/// False if the subscription is not active or is attached to a
		/// different publisher.
		/// </returns>
		bool Unsubscribe(
			ISubscriptionNoArgs subscription);

		/// <summary>
		/// Enumerates the currently attached subscriptions.
		/// Struct enumerator — no allocation. Do not mutate the subscription
		/// set (subscribe/unsubscribe/UnsubscribeAll) while enumerating.
		/// </summary>
		LinkedListEnumerable<ISubscriptionNoArgs> AllSubscriptions { get; }
	}
}
