using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators
{
	/// <summary>
	/// Base class for async pool decorators. Wraps an inner <see cref="IAsyncPool{T}"/>
	/// and routes each operation through before/after hooks.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public abstract class AAsyncDecoratorPool<T>
		: IAsyncPool<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		/// <summary>The wrapped inner pool.</summary>
		protected readonly IAsyncPool<T> innerPool;

		protected AAsyncDecoratorPool(
			IAsyncPool<T> innerPool)
		{
			this.innerPool = innerPool;
		}

		/// <summary>The wrapped inner pool.</summary>
		public IAsyncPool<T> InnerPool => innerPool;

		#region IAsyncPool

		/// <inheritdoc/>
		public virtual async Task<T> Pop(
			AsyncExecutionContext asyncContext)
		{
			await OnBeforePop(null, asyncContext).ConfigureAwait(false);

			var result = await innerPool.Pop(asyncContext).ConfigureAwait(false);

			await OnAfterPop(result, null, asyncContext).ConfigureAwait(false);

			return result;
		}

		/// <inheritdoc/>
		public virtual async Task<T> Pop(
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
		{
			await OnBeforePop(args, asyncContext).ConfigureAwait(false);

			var result = await innerPool.Pop(args, asyncContext).ConfigureAwait(false);

			await OnAfterPop(result, args, asyncContext).ConfigureAwait(false);

			return result;
		}

		/// <inheritdoc/>
		public virtual async Task<(bool Success, T Value)> TryPop(
			AsyncExecutionContext asyncContext)
		{
			var (took, element) = await innerPool.TryPop(asyncContext).ConfigureAwait(false);

			if (took)
				await OnAfterPop(element, null, asyncContext).ConfigureAwait(false);

			return (took, element);
		}

		/// <inheritdoc/>
		public virtual async Task Push(
			T element,
			AsyncExecutionContext asyncContext)
		{
			await OnBeforePush(element, asyncContext).ConfigureAwait(false);

			await innerPool.Push(element, asyncContext).ConfigureAwait(false);

			await OnAfterPush(element, asyncContext).ConfigureAwait(false);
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
			T element,
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
			=> Task.CompletedTask;

		/// <summary>Called before a push.</summary>
		protected virtual Task OnBeforePush(
			T element,
			AsyncExecutionContext asyncContext)
			=> Task.CompletedTask;

		/// <summary>Called after a push.</summary>
		protected virtual Task OnAfterPush(
			T element,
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
