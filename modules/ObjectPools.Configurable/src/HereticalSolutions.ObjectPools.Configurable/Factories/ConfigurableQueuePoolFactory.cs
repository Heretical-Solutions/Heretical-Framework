using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;

using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Configurable.Factories
{
	public class ConfigurableQueuePoolFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public ConfigurableQueuePoolFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region Build

		public ConfigurableQueuePool<T> BuildConfigurableQueuePool<T>(
			IAllocationContext<T> initialAllocationContext,
			IAllocationContext<T> additionalAllocationContext)
		{
			var queue = new Queue<T>();

			PerformInitialAllocation<T>(
				queue,
				initialAllocationContext);

			return new ConfigurableQueuePool<T>(
				queue,
				additionalAllocationContext,
				this);
		}

		private void PerformInitialAllocation<T>(
			Queue<T> queue,
			IAllocationContext<T> initialAllocationContext)
		{
			// Throws ArgumentException with a precise message on invalid rule.
			int initialAmount = initialAllocationContext
				.Descriptor
				.ResolveInitialAmount();

			for (int i = 0; i < initialAmount; i++)
			{
				var newElement = initialAllocationContext.AllocationDelegate();

				initialAllocationContext.AllocationCallback?.OnAllocated(newElement);

				queue.Enqueue(
					newElement);
			}
		}

		#endregion

		#region Resize

		public int ResizeConfigurableQueuePool<T>(
			Queue<T> queue,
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

				queue.Enqueue(
					newElement);
			}

			return currentCapacity + addedCapacity;
		}

		#endregion
	}
}
