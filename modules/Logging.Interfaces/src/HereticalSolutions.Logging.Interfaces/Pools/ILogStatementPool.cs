namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Pool for LogStatement instances to avoid GC pressure.
	/// Each Prepare() call pops a statement; each terminal operation pushes it back.
	/// </summary>
	public interface ILogStatementPool
	{
		ILogStatement Pop();

		void Push(
			ILogStatement statement);
	}
}
