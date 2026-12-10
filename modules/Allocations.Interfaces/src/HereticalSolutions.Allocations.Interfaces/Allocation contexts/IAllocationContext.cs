using System;

namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// A parameter object bundling an allocation policy for a consuming factory:
	/// how many to allocate (<see cref="Descriptor"/>), how to allocate one
	/// instance (<see cref="AllocationDelegate"/>), and what to do with each
	/// new instance (<see cref="AllocationCallback"/>).
	/// Execution of the policy — resolving the amount, looping, invoking the
	/// delegate and the callback — is the responsibility of the consuming
	/// factory, not of this object.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public interface IAllocationContext<T>
	{
		/// <summary>
		/// Gets the allocation descriptor.
		/// </summary>
		AllocationDescriptor Descriptor { get; }

		/// <summary>
		/// Gets the delegate used for the allocation.
		/// </summary>
		Func<T> AllocationDelegate { get; }

		/// <summary>
		/// Gets the callback invoked with each newly allocated instance.
		/// May be null.
		/// </summary>
		IAllocationCallback<T> AllocationCallback { get; }
	}
}
