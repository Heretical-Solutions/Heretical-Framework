namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Invokable wrapper around a two-argument delegate (<see cref="System.Action{T1,T2}"/>).
	/// </summary>
	/// <typeparam name="T1">First argument type. Contravariant.</typeparam>
	/// <typeparam name="T2">Second argument type. Contravariant.</typeparam>
	public interface IInvokableTwoArgs<in T1, in T2>
	{
		/// <summary>
		/// Invokes the underlying delegate with the given arguments.
		/// </summary>
		/// <param name="arg1">First argument passed to the delegate.</param>
		/// <param name="arg2">Second argument passed to the delegate.</param>
		void Invoke(
			T1 arg1,
			T2 arg2);
	}
}
