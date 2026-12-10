namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Factory for publishers (<see cref="IPinger"/>, <see cref="IBroadcasterSingleArg{T1}"/>,
	/// <see cref="IBroadcasterTwoArgs{T1,T2}"/>, <see cref="IBroadcasterThreeArgs{T1,T2,T3}"/>).
	/// </summary>
	/// <remarks>
	/// Publishers produced by this factory allocate only at construction
	/// (subscription storage and pooled invocation-context warm-up).
	/// Steady-state publish/subscribe/unsubscribe produces no GC allocations.
	/// </remarks>
	public interface IPublisherFactory
	{
		/// <summary>
		/// Builds a parameterless publisher.
		/// </summary>
		IPinger BuildPinger();

		/// <summary>
		/// Builds a single-argument publisher.
		/// </summary>
		/// <typeparam name="T1">Argument type.</typeparam>
		IBroadcasterSingleArg<T1> BuildBroadcasterSingleArg<T1>();

		/// <summary>
		/// Builds a two-argument publisher.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		IBroadcasterTwoArgs<T1, T2> BuildBroadcasterTwoArgs<T1, T2>();

		/// <summary>
		/// Builds a three-argument publisher.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <typeparam name="T3">Third argument type.</typeparam>
		IBroadcasterThreeArgs<T1, T2, T3> BuildBroadcasterThreeArgs<T1, T2, T3>();
	}
}
