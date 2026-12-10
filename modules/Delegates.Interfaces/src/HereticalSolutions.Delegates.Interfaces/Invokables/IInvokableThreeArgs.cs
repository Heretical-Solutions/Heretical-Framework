namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Invokable wrapper around a three-argument delegate (<see cref="System.Action{T1,T2,T3}"/>).
	/// </summary>
	/// <typeparam name="T1">First argument type. Contravariant.</typeparam>
	/// <typeparam name="T2">Second argument type. Contravariant.</typeparam>
	/// <typeparam name="T3">Third argument type. Contravariant.</typeparam>
	public interface IInvokableThreeArgs<in T1, in T2, in T3>
	{
		/// <summary>
		/// Invokes the underlying delegate with the given arguments.
		/// </summary>
		/// <param name="arg1">First argument passed to the delegate.</param>
		/// <param name="arg2">Second argument passed to the delegate.</param>
		/// <param name="arg3">Third argument passed to the delegate.</param>
		void Invoke(
			T1 arg1,
			T2 arg2,
			T3 arg3);
	}
}
