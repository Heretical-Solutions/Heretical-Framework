using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators
{
	/// <summary>
	/// Base class for async lease pool decorators. Wraps an inner
	/// <see cref="IAsyncLeasePool{T}"/>; hooks receive the lease. Forwards
	/// <see cref="TryAdopt"/> so adoption works through the decorator stack.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public abstract class AAsyncDecoratorLeasePool<T>
		: IAsyncLeasePool<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		/// <summary>The wrapped inner lease pool.</summary>
		protected readonly IAsyncLeasePool<T> innerPool;

		protected AAsyncDecoratorLeasePool(
			IAsyncLeasePool<T> innerPool)
		{
			this.innerPool = innerPool;
		}

		/// <summary>The wrapped inner lease pool.</summary>
		public IAsyncLeasePool<T> InnerPool => innerPool;

		#region IAsyncLeasePool

		/// <inheritdoc/>
		public virtual async Task<IAsyncPoolLease<T>> Pop(
			AsyncExecutionContext asyncContext)
		{
			await OnBeforePop(null, asyncContext).ConfigureAwait(false);

			var result = await innerPool.Pop(asyncContext).ConfigureAwait(false);

			await OnAfterPop(result, null, asyncContext).ConfigureAwait(false);

			return result;
		}

		/// <inheritdoc/>
		public virtual async Task<IAsyncPoolLease<T>> Pop(
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
		{
			await OnBeforePop(args, asyncContext).ConfigureAwait(false);

			var result = await innerPool.Pop(args, asyncContext).ConfigureAwait(false);

			await OnAfterPop(result, args, asyncContext).ConfigureAwait(false);

			return result;
		}

		/// <inheritdoc/>
		public virtual async Task<(bool Success, IAsyncPoolLease<T> Value)> TryPop(
			AsyncExecutionContext asyncContext)
		{
			var (took, lease) = await innerPool.TryPop(asyncContext).ConfigureAwait(false);

			if (took)
				await OnAfterPop(lease, null, asyncContext).ConfigureAwait(false);

			return (took, lease);
		}

		/// <inheritdoc/>
		public virtual async Task Push(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
		{
			await OnBeforePush(lease, asyncContext).ConfigureAwait(false);

			await innerPool.Push(lease, asyncContext).ConfigureAwait(false);

			await OnAfterPush(lease, asyncContext).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public virtual async Task<(bool Success, IAsyncPoolLease<T> Lease)> TryAdopt(
			T externalValue,
			AsyncExecutionContext asyncContext)
		{
			return await innerPool.TryAdopt(externalValue, asyncContext).ConfigureAwait(false);
		}

		#endregion

		#region Hooks

		/// <summary>Called before a pop.</summary>
		protected virtual Task OnBeforePop(
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
			=> Task.CompletedTask;

		/// <summary>Called after a successful pop.</summary>
		protected virtual Task OnAfterPop(
			IAsyncPoolLease<T> lease,
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
			=> Task.CompletedTask;

		/// <summary>Called before a push.</summary>
		protected virtual Task OnBeforePush(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
			=> Task.CompletedTask;

		/// <summary>Called after a push.</summary>
		protected virtual Task OnAfterPush(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
			=> Task.CompletedTask;

		#endregion

		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			if (innerPool is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			if (innerPool is System.IDisposable disposable)
				disposable.Dispose();
		}

		#endregion
	}
}
