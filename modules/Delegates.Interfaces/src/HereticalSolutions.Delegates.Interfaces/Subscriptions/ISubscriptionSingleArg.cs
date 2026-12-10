namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Subscription to a single-argument publisher
	/// (<see cref="ISubscribableSingleArg{T1}"/>).
	/// Wraps an <see cref="System.Action{T1}"/> handler.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public interface ISubscriptionSingleArg<T1>
		: ISubscription,
		  IInvokableSingleArg<T1>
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
			ISubscribableSingleArg<T1> publisher);
	}
}
