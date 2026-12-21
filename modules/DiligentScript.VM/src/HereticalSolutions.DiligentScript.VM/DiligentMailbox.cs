using System.Collections.Concurrent;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Per-process event inbox. The ONLY cross-thread entry point into a
	/// process: any thread may enqueue; only the owner
	/// scheduler's thread dequeues (at tick safe points).
	/// </summary>
	public sealed class DiligentMailbox
	{
		private readonly ConcurrentQueue<DiligentEventSignal> queue =
			new ConcurrentQueue<DiligentEventSignal>();

		public int Count => queue.Count;

		public void Enqueue(in DiligentEventSignal signal)
		{
			queue.Enqueue(signal);
		}

		public bool TryDequeue(out DiligentEventSignal signal)
		{
			return queue.TryDequeue(out signal);
		}

		public void Clear()
		{
			while (queue.TryDequeue(out _)) { }
		}
	}
}
