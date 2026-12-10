namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Factory for async publishers (<see cref="IAsyncPinger"/> and async
	/// broadcasters).
	/// </summary>
	/// <remarks>
	/// Publishers produced by this factory allocate only at construction
	/// (subscription storage and pooled invocation-context warm-up).
	/// Subscription management is non-allocating; awaiting handlers allocates
	/// per the <see cref="System.Threading.Tasks.Task"/>-based async model.
	/// </remarks>
	public interface IAsyncPublisherFactory
	{
		/// <summary>
		/// Builds an async parameterless publisher.
		/// </summary>
		IAsyncPinger BuildAsyncPinger();

		/// <summary>
		/// Builds an async single-argument publisher.
		/// </summary>
		/// <typeparam name="T1">Argument type.</typeparam>
		IAsyncBroadcasterSingleArg<T1> BuildAsyncBroadcasterSingleArg<T1>();

		/// <summary>
		/// Builds an async two-argument publisher.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		IAsyncBroadcasterTwoArgs<T1, T2> BuildAsyncBroadcasterTwoArgs<T1, T2>();

		/// <summary>
		/// Builds an async three-argument publisher.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <typeparam name="T3">Third argument type.</typeparam>
		IAsyncBroadcasterThreeArgs<T1, T2, T3> BuildAsyncBroadcasterThreeArgs<T1, T2, T3>();
	}
}
