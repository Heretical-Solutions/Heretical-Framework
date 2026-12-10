using System;

namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// An allocation callback that wraps an <see cref="Action{T}"/>, so trivial
	/// callbacks do not need a dedicated class.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public class DelegateAllocationCallback<T>
		: IAllocationCallback<T>
	{
		private readonly Action<T> onAllocated;

		/// <summary>
		/// Initializes a new instance of the <see cref="DelegateAllocationCallback{T}"/>
		/// class.
		/// </summary>
		/// <param name="onAllocated">The action invoked with each new instance.</param>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="onAllocated"/> is null.
		/// </exception>
		public DelegateAllocationCallback(
			Action<T> onAllocated)
		{
			if (onAllocated == null)
			{
				throw new ArgumentNullException(
					nameof(onAllocated));
			}

			this.onAllocated = onAllocated;
		}

		#region IAllocationCallback<T>

		/// <inheritdoc/>
		public void OnAllocated(
			T instance)
		{
			onAllocated(instance);
		}

		#endregion
	}
}
