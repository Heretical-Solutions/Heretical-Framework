namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Subscription to an async two-argument publisher
	/// (<see cref="IAsyncSubscribableTwoArgs{T1,T2}"/>).
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	public interface IAsyncSubscriptionTwoArgs<T1, T2>
		: ISubscription,
		  IAsyncInvokableTwoArgs<T1, T2>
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
			IAsyncSubscribableTwoArgs<T1, T2> publisher);
	}
}
