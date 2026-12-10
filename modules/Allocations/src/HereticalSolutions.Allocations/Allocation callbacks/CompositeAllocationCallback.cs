using System.Collections.Generic;

namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// An allocation callback that forwards the notification to a collection
	/// of child callbacks, in order.
	/// The constructor takes a defensive copy of the supplied callbacks, so
	/// later mutation of the source collection cannot corrupt iteration.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public class CompositeAllocationCallback<T>
		: IAllocationCallback<T>
	{
		private readonly List<IAllocationCallback<T>> callbacks;

		/// <summary>
		/// Initializes a new instance of the <see cref="CompositeAllocationCallback{T}"/>
		/// class with a defensive copy of the supplied callbacks.
		/// </summary>
		/// <param name="callbacks">The child callbacks invoked in order.</param>
		public CompositeAllocationCallback(
			IReadOnlyList<IAllocationCallback<T>> callbacks)
		{
			this.callbacks = new List<IAllocationCallback<T>>(callbacks);
		}

		#region IAllocationCallback<T>

		/// <inheritdoc/>
		public void OnAllocated(
			T instance)
		{
			foreach (var callback in callbacks)
			{
				callback.OnAllocated(instance);
			}
		}

		#endregion

		/// <summary>
		/// Adds a callback to the end of the invocation list.
		/// </summary>
		/// <param name="callback">The callback to add.</param>
		public void AddCallback(
			IAllocationCallback<T> callback)
		{
			callbacks.Add(callback);
		}

		/// <summary>
		/// Removes a callback from the invocation list.
		/// </summary>
		/// <param name="callback">The callback to remove.</param>
		public void RemoveCallback(
			IAllocationCallback<T> callback)
		{
			callbacks.Remove(callback);
		}
	}
}
