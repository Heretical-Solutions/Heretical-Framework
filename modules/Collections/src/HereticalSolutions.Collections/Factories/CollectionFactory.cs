using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Collections.Factories
{
	/// <summary>
	/// Builds the core collections. B+ trees are wired with pooled nodes
	/// (per-tree <see cref="IPool{T}"/> built through
	/// <see cref="IPoolCoreFactory"/> over a stack storage strategy), so
	/// structural operations produce no GC allocations after warm-up.
	/// </summary>
	public class CollectionFactory
		: ICollectionFactory
	{
		private const int DEFAULT_NODE_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_NODE_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly PoolPolicy nodePoolPolicy;

		public CollectionFactory(
			IPoolCoreFactory poolCoreFactory,
			ILoggerResolver loggerResolver)
		{
			this.poolCoreFactory = poolCoreFactory;

			this.loggerResolver = loggerResolver;

			// V1 parity: the node pool pre-allocates 8 nodes and grows by 8.
			nodePoolPolicy = new PoolPolicyBuilder()
				.WithInitialPopulation(
					AllocationAmount.Fixed(
						DEFAULT_NODE_POOL_INITIAL_ALLOCATION_AMOUNT))
				.WithGrowth(
					GrowthRule.Fixed(
						DEFAULT_NODE_POOL_ADDITIONAL_ALLOCATION_AMOUNT))
				.WithDrainResponse(
					EDrainResponse.EXPAND)
				.Build();
		}

		#region ICollectionFactory

		/// <inheritdoc/>
		public ICircularBuffer<T> BuildCircularBuffer<T>(
			int capacity)
		{
			if (capacity < 1)
			{
				throw new ArgumentException(
					loggerResolver
						?.GetLogger<CollectionFactory>()
						.TryFormatException(
							GetType(),
							$"CIRCULAR BUFFER CAPACITY MUST BE >= 1, WAS: {capacity}"),
					nameof(capacity));
			}

			return new CircularBuffer<T>(
				new T[capacity]);
		}

		/// <inheritdoc/>
		public IBPlusTree<T> BuildBPlusTree<T>(
			int degree = ICollectionFactory.DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<T> comparer = null)
		{
			ValidateDegree(
				degree);

			Func<BPlusTreeNode<T>> nodeAllocationDelegate =
				() => new BPlusTreeNode<T>();

			var nodePool = BuildNodePool(
				nodeAllocationDelegate);

			return new BPlusTree<T>(
				nodePool,
				degree,
				comparer);
		}

		/// <inheritdoc/>
		public IBPlusTreeMap<TKey, TValue> BuildBPlusTreeMap<TKey, TValue>(
			int degree = ICollectionFactory.DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<TKey> comparer = null)
		{
			ValidateDegree(
				degree);

			Func<BPlusTreeMapNode<TKey, TValue>> nodeAllocationDelegate =
				() => new BPlusTreeMapNode<TKey, TValue>();

			var nodePool = BuildNodePool(
				nodeAllocationDelegate);

			return new BPlusTreeMap<TKey, TValue>(
				nodePool,
				degree,
				comparer);
		}

		#endregion

		/// <summary>
		/// Builds a per-tree node pool over a stack storage strategy, allocating
		/// <see cref="DEFAULT_NODE_POOL_INITIAL_ALLOCATION_AMOUNT"/> nodes eagerly
		/// and
		/// <see cref="DEFAULT_NODE_POOL_ADDITIONAL_ALLOCATION_AMOUNT"/> nodes on growth.
		/// </summary>
		private IPool<TNode> BuildNodePool<TNode>(
			Func<TNode> nodeAllocationDelegate)
		{
			var allocationContext = new AllocationContext<TNode>(
				default,
				nodeAllocationDelegate,
				null);

			IPool<TNode> nodePool = poolCoreFactory.Build<TNode>(
				new StackStorage<TNode>(
					DEFAULT_NODE_POOL_INITIAL_ALLOCATION_AMOUNT),
				nodePoolPolicy,
				allocationContext,
				NullSyncStrategy.Instance,
				loggerResolver?.GetLogger<CollectionFactory>());

			// The pool core does not populate at construction; the V1 configurable
			// stack pool allocated its initial batch eagerly. Preserve that numeric
			// behavior by populating the initial batch here.
			if (nodePool is INumericalResizable resizable
				&& nodePoolPolicy.InitialPopulation.Count > 0)
			{
				resizable.Resize(
					nodePoolPolicy.InitialPopulation.Count);
			}

			return nodePool;
		}

		/// <summary>
		/// The ported 2026-07-29 algorithm rebalances PROACTIVELY before
		/// descending; a merge can combine child + separator + sibling of
		/// up to <c>2 * ceil(degree/2) - 1</c> keys, which must fit the
		/// <c>degree - 1</c> node capacity. That invariant holds only for
		/// EVEN degrees &gt;= 4; odd degrees are rejected here rather than
		/// crashing mid-merge.
		/// </summary>
		private void ValidateDegree(
			int degree)
		{
			if (degree < 4
				|| degree % 2 != 0)
			{
				throw new ArgumentException(
					loggerResolver
						?.GetLogger<CollectionFactory>()
						.TryFormatException(
							GetType(),
							$"B+ TREE DEGREE MUST BE EVEN AND >= 4, WAS: {degree}"),
					nameof(degree));
			}
		}
	}
}
