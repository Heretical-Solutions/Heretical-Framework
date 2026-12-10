using System.Collections;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Async lease pool list-cleanup decorator. Clears the lease's
	/// <see cref="IAsyncPoolLease{T}.Value"/> when it implements <see cref="IList"/>
	/// — not the lease itself.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class ListCleanupDecoratorAsyncLeasePool<T>
		: AAsyncDecoratorLeasePool<T>
	{
		public ListCleanupDecoratorAsyncLeasePool(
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
			if (lease != null && lease.Value is IList list)
				list.Clear();

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		protected override Task OnBeforePush(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
		{
			if (lease != null && lease.Value is IList list)
				list.Clear();

			return Task.CompletedTask;
		}
	}
}
