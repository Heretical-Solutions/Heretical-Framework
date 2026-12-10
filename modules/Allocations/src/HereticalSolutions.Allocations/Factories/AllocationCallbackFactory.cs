using System;
using System.Collections.Generic;

namespace HereticalSolutions.Allocations.Factories
{
	/// <summary>
	/// Builds allocation callbacks (composites and delegate wrappers).
	/// Instantiated through dependency injection per framework convention.
	/// </summary>
	public class AllocationCallbackFactory
	{
		/// <summary>
		/// Builds a composite callback from the supplied callbacks, invoked in
		/// order.
		/// </summary>
		public CompositeAllocationCallback<T> BuildCompositeCallback<T>(
			params IAllocationCallback<T>[] callbacks)
		{
			return new CompositeAllocationCallback<T>(
				callbacks);
		}

		/// <summary>
		/// Builds a composite callback from the supplied callbacks, invoked in
		/// order.
		/// </summary>
		public CompositeAllocationCallback<T> BuildCompositeCallback<T>(
			IReadOnlyList<IAllocationCallback<T>> callbacks)
		{
			return new CompositeAllocationCallback<T>(
				callbacks);
		}

		/// <summary>
		/// Builds a callback from the supplied callbacks: null when the source
		/// is null or empty, the single callback as-is when there is exactly
		/// one, otherwise a composite. Captures the common builder pattern of
		/// omitting the callback entirely when none were registered.
		/// </summary>
		public IAllocationCallback<T> BuildCompositeOrNull<T>(
			IReadOnlyList<IAllocationCallback<T>> callbacks)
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

			return new CompositeAllocationCallback<T>(
				callbacks);
		}

		/// <summary>
		/// Builds a callback that wraps an <see cref="Action{T}"/>.
		/// </summary>
		public DelegateAllocationCallback<T> BuildDelegateCallback<T>(
			Action<T> onAllocated)
		{
			return new DelegateAllocationCallback<T>(
				onAllocated);
		}
	}
}
