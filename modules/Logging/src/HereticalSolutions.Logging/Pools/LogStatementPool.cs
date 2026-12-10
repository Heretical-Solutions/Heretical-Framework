using System.Collections.Concurrent;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Thread-safe pool for LogStatement instances using ConcurrentBag.
	/// Falls back to creating new instances if the pool is empty.
	/// </summary>
	public class LogStatementPool
		: ILogStatementPool
	{
		private readonly ConcurrentBag<ILogStatement> pool;

		/// <summary>
		/// Initializes a new instance of the <see cref="LogStatementPool"/> class.
		/// </summary>
		public LogStatementPool()
		{
			pool = new ConcurrentBag<ILogStatement>();
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="LogStatementPool"/> class.
		/// </summary>
		/// <param name="prewarmCount"></param>
		public LogStatementPool(
			int prewarmCount)
		{
			pool = new ConcurrentBag<ILogStatement>();

			for (int i = 0; i < prewarmCount; i++)
			{
				pool.Add(new LogStatement());
			}
		}

		#region ILogStatementPool

		public ILogStatement Pop()
		{
			if (pool.TryTake(out var statement))
			{
				return statement;
			}

			return new LogStatement();
		}

		public void Push(
			ILogStatement statement)
		{
			if (statement == null)
			{
				return;
			}

			// Only pool LogStatement instances, not NullLogStatement
			if (statement is LogStatement)
			{
				pool.Add(statement);
			}
		}

		#endregion
	}
}
