using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Bags
{
	/// <summary>
	/// Per-bag stack of linked-list nodes. It is deliberately not a general
	/// object-pool framework: ownership and lifetime stay inside NonAlloc.
	/// </summary>
	internal sealed class NonAllocNodePool<T>
	{
		private readonly Stack<T> nodes = new Stack<T>();

		private readonly AllocationDescriptor additionalAllocationDescriptor;

		private readonly Func<T> allocationDelegate;

		public NonAllocNodePool(
			AllocationDescriptor initialAllocationDescriptor,
			AllocationDescriptor additionalAllocationDescriptor,
			Func<T> allocationDelegate)
		{
			this.additionalAllocationDescriptor = additionalAllocationDescriptor;
			this.allocationDelegate = allocationDelegate;

			Allocate(initialAllocationDescriptor);
		}

		public T Pop()
		{
			if (nodes.Count == 0)
			{
				Allocate(additionalAllocationDescriptor);
			}

			return nodes.Pop();
		}

		public void Push(T node)
		{
			nodes.Push(node);
		}

		private void Allocate(AllocationDescriptor descriptor)
		{
			int amount;

			switch (descriptor.Rule)
			{
				case EAllocationAmountRule.ZERO:
					amount = 0;
					break;

				case EAllocationAmountRule.ADD_ONE:
					amount = 1;
					break;

				case EAllocationAmountRule.DOUBLE_AMOUNT:
					amount = nodes.Count;
					break;

				case EAllocationAmountRule.ADD_PREDEFINED_AMOUNT:
					amount = descriptor.Amount;
					break;

				default:
					throw new ArgumentOutOfRangeException(
						nameof(descriptor),
						$"Unsupported allocation rule: {descriptor.Rule}");
			}

			for (int index = 0; index < amount; index++)
			{
				nodes.Push(allocationDelegate());
			}
		}
	}
}
