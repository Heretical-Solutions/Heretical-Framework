namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Invokable wrapper around a parameterless delegate (<see cref="System.Action"/>).
	/// </summary>
	public interface IInvokableNoArgs
	{
		/// <summary>
		/// Invokes the underlying delegate.
		/// </summary>
		void Invoke();
	}
}
