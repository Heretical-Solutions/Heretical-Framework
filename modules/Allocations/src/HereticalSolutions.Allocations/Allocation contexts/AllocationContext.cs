using System;

namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// A parameter object bundling an allocation policy for a consuming factory:
	/// how many to allocate, how to allocate one instance, and what to do with
	/// each new instance. Execution of the policy is the responsibility of the
	/// consuming factory, not of this object.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public class AllocationContext<T>
		: IAllocationContext<T>
	{
		private readonly AllocationDescriptor descriptor;

		private readonly Func<T> allocationDelegate;

		private readonly IAllocationCallback<T> allocationCallback;

		/// <summary>
		/// Initializes a new instance of the <see cref="AllocationContext{T}"/> class.
		/// </summary>
		/// <param name="descriptor">The allocation descriptor.</param>
		/// <param name="allocationDelegate">The delegate used for the allocation.</param>
		/// <param name="allocationCallback">
		/// The callback invoked with each newly allocated instance. May be null.
		/// </param>
		public AllocationContext(
			AllocationDescriptor descriptor,
			Func<T> allocationDelegate,
			IAllocationCallback<T> allocationCallback = null)
		{
			this.descriptor = descriptor;

			this.allocationDelegate = allocationDelegate;

			this.allocationCallback = allocationCallback;
		}

		#region IAllocationContext<T>

		/// <inheritdoc/>
		public AllocationDescriptor Descriptor => descriptor;

		/// <inheritdoc/>
		public Func<T> AllocationDelegate => allocationDelegate;

		/// <inheritdoc/>
		public IAllocationCallback<T> AllocationCallback => allocationCallback;

		#endregion
	}
}
