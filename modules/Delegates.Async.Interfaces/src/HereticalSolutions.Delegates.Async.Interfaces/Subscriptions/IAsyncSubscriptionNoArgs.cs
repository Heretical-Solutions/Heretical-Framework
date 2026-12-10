namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Subscription to an async parameterless publisher
	/// (<see cref="IAsyncSubscribableNoArgs"/>). Wraps an async handler
	/// (<see cref="System.Func{TResult}"/> of <see cref="System.Threading.Tasks.Task"/>
	/// with an <c>AsyncExecutionContext</c> tail).
	/// </summary>
	public interface IAsyncSubscriptionNoArgs
		: ISubscription,
		  IAsyncInvokableNoArgs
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
			IAsyncSubscribableNoArgs publisher);
	}
}
