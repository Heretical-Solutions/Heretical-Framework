using System;

using HereticalSolutions.Allocations;

using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Configurable.Factories
{
	public class ConfigurablePackedArrayPoolFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public ConfigurablePackedArrayPoolFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region Build

		public ConfigurablePackedArrayPool<T> BuildConfigurablePackedArrayPool<T>(
			IAllocationContext<T> initialAllocationContext,
			IAllocationContext<T> additionalAllocationContext)
		{
			var logger = loggerResolver?
				.GetLogger<ConfigurablePackedArrayPool<T>>();

			// Throws ArgumentException with a precise message on invalid rule.
			int initialAmount = initialAllocationContext
				.Descriptor
				.ResolveInitialAmount();

			T[] contents = new T[initialAmount];

			PerformInitialAllocation<T>(
				initialAmount,
				contents,
				initialAllocationContext);

			return new ConfigurablePackedArrayPool<T>(
				contents,
				additionalAllocationContext,
				this,
				logger);
		}

		private void PerformInitialAllocation<T>(
			int initialAmount,
			T[] contents,
			IAllocationContext<T> allocationContext)
		{
			for (int i = 0; i < initialAmount; i++)
			{
				var newElement = allocationContext.AllocationDelegate();

				allocationContext.AllocationCallback?.OnAllocated(
					newElement);

				contents[i] = newElement;
			}
		}

		#endregion

		#region Resize

		public T[] ResizeConfigurablePackedArrayPool<T>(
			T[] packedArray,
			IAllocationContext<T> allocationContext)
		{
			int currentCapacity = packedArray.Length;

			// Throws ArgumentException with a precise message on invalid rule.
			int addedCapacity = allocationContext
				.Descriptor
				.ResolveAdditionalAmount(
					currentCapacity);

			int newCapacity = currentCapacity + addedCapacity;

			T[] newContents = new T[newCapacity];

			FillNewArrayWithContents<T>(
				packedArray,
				newContents,
				allocationContext);

			return newContents;
		}

		#endregion

		private void FillNewArrayWithContents<T>(
			T[] oldContents,
			T[] newContents,
			IAllocationContext<T> allocationContext)
		{
			for (int i = 0; i < oldContents.Length; i++)
			{
				newContents[i] = oldContents[i];
			}

			for (int i = oldContents.Length; i < newContents.Length; i++)
			{
				var newElement = allocationContext.AllocationDelegate();

				allocationContext.AllocationCallback?.OnAllocated(
					newElement);

				newContents[i] = newElement;
			}
		}
	}
}
