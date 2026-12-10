namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Subscription to an async three-argument publisher
	/// (<see cref="IAsyncSubscribableThreeArgs{T1,T2,T3}"/>).
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	public interface IAsyncSubscriptionThreeArgs<T1, T2, T3>
		: ISubscription,
		  IAsyncInvokableThreeArgs<T1, T2, T3>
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
			IAsyncSubscribableThreeArgs<T1, T2, T3> publisher);
	}
}
