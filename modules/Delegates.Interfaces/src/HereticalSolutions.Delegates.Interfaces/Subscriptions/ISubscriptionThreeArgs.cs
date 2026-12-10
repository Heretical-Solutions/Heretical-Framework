namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Subscription to a three-argument publisher
	/// (<see cref="ISubscribableThreeArgs{T1,T2,T3}"/>).
	/// Wraps an <see cref="System.Action{T1,T2,T3}"/> handler.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	public interface ISubscriptionThreeArgs<T1, T2, T3>
		: ISubscription,
		  IInvokableThreeArgs<T1, T2, T3>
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
			ISubscribableThreeArgs<T1, T2, T3> publisher);
	}
}
