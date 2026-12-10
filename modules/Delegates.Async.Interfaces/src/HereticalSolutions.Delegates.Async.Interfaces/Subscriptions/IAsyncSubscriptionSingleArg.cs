namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Subscription to an async single-argument publisher
	/// (<see cref="IAsyncSubscribableSingleArg{T1}"/>).
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public interface IAsyncSubscriptionSingleArg<T1>
		: ISubscription,
		  IAsyncInvokableSingleArg<T1>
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
			IAsyncSubscribableSingleArg<T1> publisher);
	}
}
