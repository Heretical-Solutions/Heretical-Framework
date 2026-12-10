using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Allocations.Async
{
	/// <summary>
	/// An async allocation callback that wraps a delegate, so trivial callbacks
	/// do not need a dedicated class.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public class AsyncDelegateAllocationCallback<T>
		: IAsyncAllocationCallback<T>
	{
		private readonly Func<T, AsyncExecutionContext, Task> onAllocated;

		/// <summary>
		/// Initializes a new instance of the <see cref="AsyncDelegateAllocationCallback{T}"/>
		/// class.
		/// </summary>
		/// <param name="onAllocated">The delegate invoked with each new instance.</param>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="onAllocated"/> is null.
		/// </exception>
		public AsyncDelegateAllocationCallback(
			Func<T, AsyncExecutionContext, Task> onAllocated)
		{
			if (onAllocated == null)
			{
				throw new ArgumentNullException(
					nameof(onAllocated));
			}

			this.onAllocated = onAllocated;
		}

		#region IAsyncAllocationCallback<T>

		/// <inheritdoc/>
		public Task OnAllocated(
			T instance,

			// Async tail
			AsyncExecutionContext asyncContext)
		{
			return onAllocated(
				instance,

				asyncContext);
		}

		#endregion
	}
}
