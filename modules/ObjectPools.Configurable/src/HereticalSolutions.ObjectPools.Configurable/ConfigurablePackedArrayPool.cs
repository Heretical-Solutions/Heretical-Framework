using System;
using HereticalSolutions.Allocations;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Configurable.Factories;

namespace HereticalSolutions.ObjectPools.Configurable
{
	public class ConfigurablePackedArrayPool<T>
		: IPool<T>,
		  IResizable,
		  IAllocationContextResizable<T>,
		  ICleanuppable,
		  IDisposable
	{
		private readonly IAllocationContext<T> allocationContext;

		private readonly ConfigurablePackedArrayPoolFactory factory;

		private readonly ILogger logger;

		private T[] packedArray;

		private int allocatedCount;

		public ConfigurablePackedArrayPool(
			T[] packedArray,
			IAllocationContext<T> allocationContext,
			ConfigurablePackedArrayPoolFactory factory,
			ILogger logger)
		{
			this.packedArray = packedArray;

			this.allocationContext = allocationContext;

			this.factory = factory;

			this.logger = logger;

			allocatedCount = 0;
		}

		#region IPool

		public T Pop()
		{
			if (allocatedCount >= packedArray.Length)
			{
				Resize();
			}

			T result = packedArray[allocatedCount];

			allocatedCount++;

			return result;
		}

		public T Pop(
			IPoolPopArgument[] args)
		{
			return Pop();
		}

		public bool TryPop(
			out T element)
		{
			if (allocatedCount < packedArray.Length)
			{
				element = packedArray[allocatedCount];

				allocatedCount++;

				return true;
			}

			element = default;

			return false;
		}

		public void Push(
			T instance)
		{
			int lastAllocatedItemIndex = allocatedCount - 1;

			if (lastAllocatedItemIndex < 0)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"ATTEMPT TO PUSH AN ITEM WHEN NO ITEMS ARE ALLOCATED");

				return;
			}

			int instanceIndex = Array.IndexOf(
				packedArray,
				instance);

			if (instanceIndex == -1)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"ATTEMPT TO PUSH AN ITEM TO PACKED ARRAY IT DOES NOT BELONG TO");

				return;
			}

			if (instanceIndex > lastAllocatedItemIndex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"ATTEMPT TO PUSH AN ALREADY PUSHED ITEM: {instanceIndex}");

				return;
			}

			if (instanceIndex != lastAllocatedItemIndex)
			{
				// Swap pushed element and last allocated element
				(packedArray[lastAllocatedItemIndex], packedArray[instanceIndex]) = (packedArray[instanceIndex], packedArray[lastAllocatedItemIndex]);
			}

			allocatedCount--;
		}

		#endregion

		#region IAllocationResizable

		public void Resize()
		{
			packedArray = factory.ResizeConfigurablePackedArrayPool(
				packedArray,
				allocationContext);
		}

		#endregion

		#region IAllocationContextResizable

		public void Resize(
			IAllocationContext<T> allocationContext)
		{
			packedArray = factory.ResizeConfigurablePackedArrayPool(
				packedArray,
				allocationContext);
		}

		#endregion

		#region ICleanUppable

		public void Cleanup()
		{
			foreach (var item in packedArray)
			{
				if (item is ICleanuppable)
				{
					(item as ICleanuppable).Cleanup();
				}
			}

			allocatedCount = 0;
		}

		#endregion

		#region IDisposable

		public void Dispose()
		{
			foreach (var item in packedArray)
			{
				if (item is IDisposable)
				{
					(item as IDisposable).Dispose();
				}
			}

			for (int i = 0; i < packedArray.Length; i++)
			{
				packedArray[i] = default;
			}

			allocatedCount = 0;
		}

		#endregion
	}
}
