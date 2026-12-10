using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Allocations.Async
{
	/// <summary>
	/// An async allocation callback that forwards the notification to a
	/// collection of child callbacks, awaiting each in order (invocation order
	/// is load-bearing: facade wiring before push-back subscriptions).
	/// The constructor takes a defensive copy of the supplied callbacks, so
	/// later mutation of the source collection cannot corrupt iteration.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public class AsyncCompositeAllocationCallback<T>
		: IAsyncAllocationCallback<T>
	{
		private readonly List<IAsyncAllocationCallback<T>> callbacks;

		/// <summary>
		/// Initializes a new instance of the <see cref="AsyncCompositeAllocationCallback{T}"/>
		/// class with a defensive copy of the supplied callbacks.
		/// </summary>
		/// <param name="callbacks">The child callbacks invoked in order.</param>
		public AsyncCompositeAllocationCallback(
			IReadOnlyList<IAsyncAllocationCallback<T>> callbacks)
		{
			this.callbacks = new List<IAsyncAllocationCallback<T>>(callbacks);
		}

		#region IAsyncAllocationCallback<T>

		/// <inheritdoc/>
		public async Task OnAllocated(
			T instance,

			// Async tail
			AsyncExecutionContext asyncContext)
		{
			foreach (var callback in callbacks)
			{
				await callback.OnAllocated(
					instance,

					asyncContext);
			}
		}

		#endregion

		/// <summary>
		/// Adds a callback to the end of the invocation list.
		/// </summary>
		/// <param name="callback">The callback to add.</param>
		public void AddCallback(
			IAsyncAllocationCallback<T> callback)
		{
			callbacks.Add(callback);
		}

		/// <summary>
		/// Removes a callback from the invocation list.
		/// </summary>
		/// <param name="callback">The callback to remove.</param>
		public void RemoveCallback(
			IAsyncAllocationCallback<T> callback)
		{
			callbacks.Remove(callback);
		}
	}
}
