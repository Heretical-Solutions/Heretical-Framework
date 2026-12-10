using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Monitor-based synchronization strategy for sync pool cores.
	/// </summary>
	public sealed class LockSyncStrategy
		: ISyncStrategy
	{
		private readonly object lockObject = new object();

		/// <inheritdoc/>
		public void Enter()
		{
			Monitor.Enter(lockObject);
		}

		/// <inheritdoc/>
		public void Exit()
		{
			Monitor.Exit(lockObject);
		}

		/// <inheritdoc/>
		public Task EnterAsync(
			AsyncExecutionContext asyncContext)
		{
			Monitor.Enter(lockObject);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task ExitAsync()
		{
			Monitor.Exit(lockObject);

			return Task.CompletedTask;
		}
	}
}
