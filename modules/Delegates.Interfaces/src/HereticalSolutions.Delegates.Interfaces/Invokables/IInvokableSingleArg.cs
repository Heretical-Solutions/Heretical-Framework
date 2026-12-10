namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Invokable wrapper around a single-argument delegate (<see cref="System.Action{T1}"/>).
	/// </summary>
	/// <typeparam name="T1">Argument type. Contravariant.</typeparam>
	public interface IInvokableSingleArg<in T1>
	{
		/// <summary>
		/// Invokes the underlying delegate with the given argument.
		/// </summary>
		/// <param name="arg">Argument passed to the delegate.</param>
		void Invoke(
			T1 arg);
	}
}
