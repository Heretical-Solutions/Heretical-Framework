namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Subscription to a parameterless publisher (<see cref="ISubscribableNoArgs"/>).
	/// Wraps an <see cref="System.Action"/> handler.
	/// </summary>
	public interface ISubscriptionNoArgs
		: ISubscription,
		  IInvokableNoArgs
	{
		/// <summary>
		/// Attaches this subscription to the given publisher.
		/// </summary>
		/// <param name="publisher">Publisher to subscribe to.</param>
		/// <returns>
		/// False if the subscription is already active or still attached to
		/// another publisher.
		/// </returns>
		bool Subscribe(
			ISubscribableNoArgs publisher);
	}
}
