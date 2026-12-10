using System;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Allocations.Async
{
	/// <summary>
	/// An async parameter object bundling an allocation policy for a consuming
	/// async factory: how many to allocate (<see cref="Descriptor"/>), how to
	/// allocate one instance (<see cref="AllocationDelegate"/>), and what to do
	/// with each new instance (<see cref="AllocationCallback"/>).
	/// Execution of the policy — resolving the amount, looping, invoking the
	/// delegate and the callback — is the responsibility of the consuming
	/// factory, not of this object.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public interface IAsyncAllocationContext<T>
	{
		/// <summary>
		/// Gets the allocation descriptor.
		/// </summary>
		AllocationDescriptor Descriptor { get; }

		/// <summary>
		/// Gets the delegate used for the allocation.
		/// </summary>
		Func<Task<T>> AllocationDelegate { get; }

		/// <summary>
		/// Gets the callback invoked with each newly allocated instance.
		/// May be null.
		/// </summary>
		IAsyncAllocationCallback<T> AllocationCallback { get; }
	}
}
