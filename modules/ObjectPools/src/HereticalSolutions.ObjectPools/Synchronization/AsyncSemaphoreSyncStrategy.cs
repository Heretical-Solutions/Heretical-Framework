using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Async-semaphore synchronization strategy for async pool cores. Uses a
	/// <see cref="SemaphoreSlim"/> so the lock can be held across <c>await</c>
	/// boundaries (which a <c>lock</c> statement cannot).
	/// </summary>
	public sealed class AsyncSemaphoreSyncStrategy
		: ISyncStrategy
	{
		private readonly SemaphoreSlim semaphore = new SemaphoreSlim(1, 1);

		/// <inheritdoc/>
		public void Enter()
		{
			semaphore.Wait();
		}

		/// <inheritdoc/>
		public void Exit()
		{
			semaphore.Release();
		}

		/// <inheritdoc/>
		public async Task EnterAsync(
			AsyncExecutionContext asyncContext)
		{
			var token = asyncContext != null
				? asyncContext.CancellationToken
				: CancellationToken.None;

			await semaphore.WaitAsync(token).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public Task ExitAsync()
		{
			semaphore.Release();

			return Task.CompletedTask;
		}
	}
}
