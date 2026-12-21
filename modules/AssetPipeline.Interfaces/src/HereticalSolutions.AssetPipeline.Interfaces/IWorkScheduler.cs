namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Worker-thread scheduler used by <c>AcquireAsync</c> to run payload reads
	/// and deserializations off the ticking thread.
	///
	/// A minimal <see cref="System.Threading.Tasks.Task.Run(System.Action)"/>-backed default
	/// (<c>TaskWorkScheduler</c>) ships with the runtime; hosts may substitute
	/// the ticket-backed worker via <c>AssetRuntimeSettings.WorkScheduler</c>.
	/// </summary>
	public interface IWorkScheduler
	{
		/// <summary>
		/// Queues work to run off the calling thread. Implementations must
		/// guarantee that <paramref name="work"/> runs exactly once. Exceptions
		/// thrown by <paramref name="work"/> are swallowed by the scheduler's
		/// caller contract — schedulers must not propagate them to their own
		/// pump (the runtime wraps its work items).
		/// </summary>
		void Enqueue(System.Action work);
	}
}
