using System.Collections.Concurrent;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Thread-safe pool for LogEntry instances using ConcurrentBag.
	/// Falls back to creating new instances if the pool is empty.
	/// </summary>
	public class LogEntryPool
		: ILogEntryPool
	{
		private readonly ConcurrentBag<ILogEntry> pool;

		/// <summary>
		/// Initializes a new instance of the <see cref="LogEntryPool"/> class.
		/// </summary>
		public LogEntryPool()
		{
			pool = new ConcurrentBag<ILogEntry>();
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="LogEntryPool"/> class.
		/// </summary>
		/// <param name="prewarmCount"></param>
		public LogEntryPool(
			int prewarmCount)
		{
			pool = new ConcurrentBag<ILogEntry>();

			for (int i = 0; i < prewarmCount; i++)
			{
				pool.Add(new LogEntry());
			}
		}

		#region ILogEntryPool

		public ILogEntry Pop()
		{
			if (pool.TryTake(out var entry))
			{
				return entry;
			}

			return new LogEntry();
		}

		public void Push(
			ILogEntry entry)
		{
			if (entry == null)
			{
				return;
			}

			entry.Cleanup();

			pool.Add(entry);
		}

		#endregion
	}
}
