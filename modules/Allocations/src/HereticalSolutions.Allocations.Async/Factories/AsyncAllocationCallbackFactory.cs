using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Allocations.Async.Factories
{
	/// <summary>
	/// Builds async allocation callbacks (composites and delegate wrappers).
	/// Instantiated through dependency injection per framework convention.
	/// </summary>
	public class AsyncAllocationCallbackFactory
	{
		/// <summary>
		/// Builds a composite callback from the supplied callbacks, awaited in
		/// order.
		/// </summary>
		public AsyncCompositeAllocationCallback<T> BuildAsyncCompositeCallback<T>(
			params IAsyncAllocationCallback<T>[] callbacks)
		{
			return new AsyncCompositeAllocationCallback<T>(
				callbacks);
		}

		/// <summary>
		/// Builds a composite callback from the supplied callbacks, awaited in
		/// order.
		/// </summary>
		public AsyncCompositeAllocationCallback<T> BuildAsyncCompositeCallback<T>(
			IReadOnlyList<IAsyncAllocationCallback<T>> callbacks)
		{
			return new AsyncCompositeAllocationCallback<T>(
				callbacks);
		}

		/// <summary>
		/// Builds a callback from the supplied callbacks: null when the source
		/// is null or empty, the single callback as-is when there is exactly
		/// one, otherwise a composite. Captures the common builder pattern of
		/// omitting the callback entirely when none were registered.
		/// </summary>
		public IAsyncAllocationCallback<T> BuildAsyncCompositeOrNull<T>(
			IReadOnlyList<IAsyncAllocationCallback<T>> callbacks)
		{
			if (callbacks == null
				|| callbacks.Count == 0)
			{
				return null;
			}

			if (callbacks.Count == 1)
			{
				return callbacks[0];
			}

			return new AsyncCompositeAllocationCallback<T>(
				callbacks);
		}

		/// <summary>
		/// Builds a callback that wraps a delegate.
		/// </summary>
		public AsyncDelegateAllocationCallback<T> BuildAsyncDelegateCallback<T>(
			Func<T, AsyncExecutionContext, Task> onAllocated)
		{
			return new AsyncDelegateAllocationCallback<T>(
				onAllocated);
		}
	}
}
