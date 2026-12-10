using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A synchronization strategy consumed by the pool core. Chosen at build time;
	/// the core never branches on "am I thread-safe" per call. Drain policies that
	/// mutate shared state beyond a simple take (recycle, wait, grow) execute under
	/// this strategy. Implementations: <c>NullSyncStrategy</c> (zero cost,
	/// single-threaded), <c>LockSyncStrategy</c> (monitor), and
	/// <c>AsyncSemaphoreSyncStrategy</c> (async semaphore).
	/// </summary>
	public interface ISyncStrategy
	{
		/// <summary>Enters the critical section (sync).</summary>
		void Enter();

		/// <summary>Exits the critical section (sync).</summary>
		void Exit();

		/// <summary>Enters the critical section (async), honouring cancellation.</summary>
		/// <param name="asyncContext">Async execution context (cancellation).</param>
		Task EnterAsync(
			AsyncExecutionContext asyncContext);

		/// <summary>Exits the critical section (async).</summary>
		Task ExitAsync();
	}
}
