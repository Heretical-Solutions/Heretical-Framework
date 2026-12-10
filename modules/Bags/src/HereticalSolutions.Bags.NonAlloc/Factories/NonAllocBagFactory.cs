using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Bags.Factories
{
	/// <summary>
	/// Builds node-pooled linked-list bags, each with its own internal node
	/// pool. Allocation happens only at construction and on pool growth;
	/// steady-state push/pop churn produces no GC garbage.
	/// </summary>
	public class NonAllocBagFactory
		: INonAllocBagFactory
	{
		private const int DEFAULT_NODE_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_NODE_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly AllocationDescriptor
			defaultNodePoolInitialAllocationDescriptor;

		private readonly AllocationDescriptor
			defaultNodePoolAdditionalAllocationDescriptor;

		public NonAllocBagFactory()
			: this(
				DEFAULT_NODE_POOL_INITIAL_ALLOCATION_AMOUNT,
				DEFAULT_NODE_POOL_ADDITIONAL_ALLOCATION_AMOUNT)
		{
		}

		public NonAllocBagFactory(
			int defaultInitialAllocationAmount,
			int defaultAdditionalAllocationAmount)
		{
			defaultNodePoolInitialAllocationDescriptor =
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,

					Amount = defaultInitialAllocationAmount,
				};

			defaultNodePoolAdditionalAllocationDescriptor =
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,

					Amount = defaultAdditionalAllocationAmount,
				};
		}

		#region INonAllocBagFactory

		/// <inheritdoc/>
		public IBag<T> BuildNonAllocLinkedListBag<T>()
		{
			return BuildNonAllocLinkedListBag<T>(
				defaultNodePoolInitialAllocationDescriptor,
				defaultNodePoolAdditionalAllocationDescriptor);
		}

		#endregion

		/// <summary>
		/// Builds a node-pooled bag with explicit pool allocation
		/// descriptors (initial pool size and growth step).
		/// </summary>
		public NonAllocLinkedListBag<T> BuildNonAllocLinkedListBag<T>(
			AllocationDescriptor initialAllocationDescriptor,
			AllocationDescriptor additionalAllocationDescriptor)
		{
			var linkedList = new LinkedList<T>();

			static LinkedListNode<T> AllocationDelegate() =>
				new LinkedListNode<T>(default);

			return new NonAllocLinkedListBag<T>(
				linkedList,
				new NonAllocNodePool<LinkedListNode<T>>(
					initialAllocationDescriptor,
					additionalAllocationDescriptor,
					AllocationDelegate));
		}
	}
}
