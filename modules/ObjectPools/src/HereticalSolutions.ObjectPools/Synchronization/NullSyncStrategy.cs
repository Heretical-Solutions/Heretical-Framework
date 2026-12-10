using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// No-op synchronization strategy for single-threaded pools. Zero cost.
	/// </summary>
	public sealed class NullSyncStrategy
		: ISyncStrategy
	{
		/// <summary>A shared instance.</summary>
		public static readonly NullSyncStrategy Instance = new NullSyncStrategy();

		private NullSyncStrategy()
		{
		}

		/// <inheritdoc/>
		public void Enter()
		{
		}

		/// <inheritdoc/>
		public void Exit()
		{
		}

		/// <inheritdoc/>
		public Task EnterAsync(
			AsyncExecutionContext asyncContext)
		{
			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task ExitAsync()
		{
			return Task.CompletedTask;
		}
	}
}
