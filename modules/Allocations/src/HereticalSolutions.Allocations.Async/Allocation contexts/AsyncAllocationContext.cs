using System;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Allocations.Async
{
	/// <summary>
	/// An async parameter object bundling an allocation policy for a consuming
	/// async factory: how many to allocate, how to allocate one instance, and
	/// what to do with each new instance. Execution of the policy is the
	/// responsibility of the consuming factory, not of this object.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public class AsyncAllocationContext<T>
		: IAsyncAllocationContext<T>
	{
		private readonly AllocationDescriptor descriptor;

		private readonly Func<Task<T>> allocationDelegate;

		private readonly IAsyncAllocationCallback<T> allocationCallback;

		/// <summary>
		/// Initializes a new instance of the <see cref="AsyncAllocationContext{T}"/> class.
		/// </summary>
		/// <param name="descriptor">The allocation descriptor.</param>
		/// <param name="allocationDelegate">The delegate used for the allocation.</param>
		/// <param name="allocationCallback">
		/// The callback invoked with each newly allocated instance. May be null.
		/// </param>
		public AsyncAllocationContext(
			AllocationDescriptor descriptor,
			Func<Task<T>> allocationDelegate,
			IAsyncAllocationCallback<T> allocationCallback = null)
		{
			this.descriptor = descriptor;

			this.allocationDelegate = allocationDelegate;

			this.allocationCallback = allocationCallback;
		}

		#region IAsyncAllocationContext<T>

		/// <inheritdoc/>
		public AllocationDescriptor Descriptor => descriptor;

		/// <inheritdoc/>
		public Func<Task<T>> AllocationDelegate => allocationDelegate;

		/// <inheritdoc/>
		public IAsyncAllocationCallback<T> AllocationCallback => allocationCallback;

		#endregion
	}
}
