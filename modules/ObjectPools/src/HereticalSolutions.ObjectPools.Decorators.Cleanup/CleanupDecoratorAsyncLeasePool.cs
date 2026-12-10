using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Async lease pool cleanup decorator. Cleans the lease's
	/// <see cref="IAsyncPoolLease{T}.Value"/> — not the lease itself.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class CleanupDecoratorAsyncLeasePool<T>
		: AAsyncDecoratorLeasePool<T>
	{
		public CleanupDecoratorAsyncLeasePool(
			IAsyncLeasePool<T> innerPool)
			: base(innerPool)
		{
		}

		/// <inheritdoc/>
		protected override Task OnAfterPop(
			IAsyncPoolLease<T> lease,
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
		{
			if (lease != null && lease.Value is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		protected override Task OnBeforePush(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
		{
			if (lease != null && lease.Value is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();

			return Task.CompletedTask;
		}
	}
}
