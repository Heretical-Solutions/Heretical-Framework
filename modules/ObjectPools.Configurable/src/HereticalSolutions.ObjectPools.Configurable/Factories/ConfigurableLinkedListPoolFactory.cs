using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;

using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Configurable.Factories
{
	public class ConfigurableLinkedListPoolFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public ConfigurableLinkedListPoolFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region Build

		public ConfigurableLinkedListPool<T>
			BuildConfigurableLinkedListPool<T>(
				IAllocationContext<T> initialAllocationContext,
				IAllocationContext<T> additionalAllocationContext)
		{
			var linkedList = new LinkedList<T>();

			PerformInitialAllocation<T>(
				linkedList,
				initialAllocationContext);

			return new ConfigurableLinkedListPool<T>(
				linkedList,
				additionalAllocationContext,
				this);
		}

		private void PerformInitialAllocation<T>(
			LinkedList<T> linkedList,
			IAllocationContext<T> initialAllocationContext)
		{
			// Throws ArgumentException with a precise message on invalid rule.
			int initialAmount = initialAllocationContext
				.Descriptor
				.ResolveInitialAmount();

			for (int i = 0; i < initialAmount; i++)
			{
				var newElement = initialAllocationContext.AllocationDelegate();

				initialAllocationContext.AllocationCallback?.OnAllocated(
					newElement);

				linkedList.AddFirst(
					newElement);
			}
		}

		#endregion

		#region Resize

		public int ResizeConfigurableLinkedListPool<T>(
			LinkedList<T> linkedList,
			int currentCapacity,
			IAllocationContext<T> allocationContext)
		{
			// Throws ArgumentException with a precise message on invalid rule.
			int addedCapacity = allocationContext
				.Descriptor
				.ResolveAdditionalAmount(
					currentCapacity);

			for (int i = 0; i < addedCapacity; i++)
			{
				var newElement = allocationContext.AllocationDelegate();

				allocationContext.AllocationCallback?.OnAllocated(
					newElement);

				linkedList.AddFirst(
					newElement);
			}

			return currentCapacity + addedCapacity;
		}

		#endregion
	}
}
