using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;

using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Configurable.Factories
{
	public class ConfigurableStackPoolFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public ConfigurableStackPoolFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region Build

		public ConfigurableStackPool<T> BuildConfigurableStackPool<T>(
			IAllocationContext<T> initialAllocationContext,
			IAllocationContext<T> additionalAllocationContext)
		{
			var stack = new Stack<T>();

			PerformInitialAllocation<T>(
				stack,
				initialAllocationContext);

			return new ConfigurableStackPool<T>(
				stack,
				additionalAllocationContext,
				this);
		}

		private void PerformInitialAllocation<T>(
			Stack<T> stack,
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

				stack.Push(
					newElement);
			}
		}

		#endregion

		#region Resize

		public int ResizeConfigurableStackPool<T>(
			Stack<T> stack,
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

				allocationContext.AllocationCallback?.OnAllocated(newElement);

				stack.Push(
					newElement);
			}

			return currentCapacity + addedCapacity;
		}

		#endregion
	}
}
