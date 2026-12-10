using System.Threading;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Decorator that wraps a sink with a SemaphoreSlim for thread safety.
	/// Each sink that needs thread safety gets its own semaphore.
	/// </summary>
	public class SinkWithSemaphore
		: ILogSink
	{
		private readonly ILogSink innerSink;

		private readonly SemaphoreSlim semaphore;

		/// <summary>
		/// Initializes a new instance of the <see cref="SinkWithSemaphore"/> class.
		/// </summary>
		/// <param name="innerSink"></param>
		public SinkWithSemaphore(
			ILogSink innerSink)
		{
			this.innerSink = innerSink;

			semaphore = new SemaphoreSlim(
				1,
				1);
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="SinkWithSemaphore"/> class.
		/// </summary>
		/// <param name="innerSink"></param>
		/// <param name="semaphore"></param>
		public SinkWithSemaphore(
			ILogSink innerSink,
			SemaphoreSlim semaphore)
		{
			this.innerSink = innerSink;

			this.semaphore = semaphore;
		}

		#region ILogSink

		public void Emit(
			ILogEntry entry)
		{
			semaphore.Wait();

			try
			{
				innerSink.Emit(entry);
			}
			finally
			{
				semaphore.Release();
			}
		}

		public string FormatException(
			ILogEntry entry)
		{
			semaphore.Wait();

			try
			{
				return innerSink.FormatException(entry);
			}
			finally
			{
				semaphore.Release();
			}
		}

		#endregion
	}
}
