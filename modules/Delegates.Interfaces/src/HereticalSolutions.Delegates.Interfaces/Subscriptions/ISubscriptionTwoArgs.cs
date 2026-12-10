namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Subscription to a two-argument publisher
	/// (<see cref="ISubscribableTwoArgs{T1,T2}"/>).
	/// Wraps an <see cref="System.Action{T1,T2}"/> handler.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	public interface ISubscriptionTwoArgs<T1, T2>
		: ISubscription,
		  IInvokableTwoArgs<T1, T2>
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
			ISubscribableTwoArgs<T1, T2> publisher);
	}
}
