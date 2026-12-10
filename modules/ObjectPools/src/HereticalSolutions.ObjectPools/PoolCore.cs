using HereticalSolutions.Allocations;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The single sync pool core. Owns the storage strategy, lifecycle policy,
	/// allocation context, and sync strategy. All drain/grow/shrink/dispose logic
	/// lives here, once — storage strategies supply only collection verbs. Drain
	/// behaviour is dispatched to a strategy selected at construction from
	/// <see cref="PoolPolicy.DrainResponse"/>.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public class PoolCore<T>
		: IPool<T>,
		  IResizable,
		  INumericalResizable,
		  ICleanuppable,
		  System.IDisposable
	{
		protected readonly IPoolStorage<T> storage;

		protected readonly PoolPolicy policy;

		protected readonly IAllocationContext<T> allocationContext;

		protected readonly ISyncStrategy sync;

		protected readonly ILogger logger;

		private readonly IDrainStrategy drain;

		private readonly PoppedElementTracker<T> tracker;

		public PoolCore(
			IPoolStorage<T> storage,
			PoolPolicy policy,
			IAllocationContext<T> allocationContext,
			ISyncStrategy sync,
			ILogger logger)
		{
			this.storage = storage;
			this.policy = policy;
			this.allocationContext = allocationContext;
			this.sync = sync;
			this.logger = logger;

			drain = SelectDrainStrategy(policy.DrainResponse);

			tracker = policy.TrackPoppedOnDispose
				? new PoppedElementTracker<T>()
				: null;
		}

		/// <summary>The pool's lifecycle policy.</summary>
		public PoolPolicy Policy => policy;

		private static IDrainStrategy SelectDrainStrategy(
			EDrainResponse response)
		{
			switch (response)
			{
				case EDrainResponse.EXPAND:
					return ExpandDrainStrategy.Instance;

				case EDrainResponse.TRY_POP:
				case EDrainResponse.THROW:
				default:
					return FailDrainStrategy.Instance;
			}
		}

		#region IPool

		/// <inheritdoc/>
		public T Pop()
		{
			sync.Enter();

			try
			{
				if (storage.TryTake(out var element))
				{
					tracker?.OnPopped(element);

					return element;
				}

				return PopOnDrain();
			}
			finally
			{
				sync.Exit();
			}
		}

		/// <inheritdoc/>
		public T Pop(
			IPoolPopArgument[] args)
		{
			// Base pools have no argument handlers; warn on any supplied argument
			// rather than silently dropping it.
			if (args != null && args.Length > 0)
			{
				logger?.LogWarning(
					$"PoolCore<{typeof(T).Name}>.Pop: {args.Length} pop argument(s) supplied but the base pool has no argument handlers. First: {args[0]?.GetType().Name}.");
			}

			return Pop();
		}

		/// <inheritdoc/>
		public bool TryPop(
			out T element)
		{
			sync.Enter();

			try
			{
				if (storage.TryTake(out element))
				{
					tracker?.OnPopped(element);

					return true;
				}

				return false;
			}
			finally
			{
				sync.Exit();
			}
		}

		/// <inheritdoc/>
		public void Push(
			T element)
		{
			sync.Enter();

			try
			{
				storage.Add(element);

				tracker?.OnPushed(element);

				TryShrinkOnPush();
			}
			finally
			{
				sync.Exit();
			}
		}

		#endregion

		#region Drain / grow / shrink

		private T PopOnDrain()
		{
			int growAmount;

			var outcome = drain.Resolve(
				policy,
				storage.Capacity,
				out growAmount,
				logger);

			if (outcome == EDrainOutcome.GROW_AND_RETRY && growAmount > 0)
			{
				GrowStorage(growAmount);

				if (storage.TryTake(out var element))
				{
					tracker?.OnPopped(element);

					return element;
				}
			}

			throw new PoolExhaustedException(
				$"PoolCore<{typeof(T).Name}>.Pop: no element available and drain policy '{policy.DrainResponse}' did not yield one.");
		}

		private void GrowStorage(
			int additionalAmount)
		{
			storage.Grow(
				additionalAmount,
				AllocateValue);
		}

		/// <summary>
		/// Allocates one value via the allocation context and invokes its callback.
		/// Extracted so storage growth and explicit resize share the path.
		/// </summary>
		protected virtual T AllocateValue()
		{
			T value = allocationContext.AllocationDelegate();

			allocationContext.AllocationCallback?.OnAllocated(value);

			return value;
		}

		private void TryShrinkOnPush()
		{
			if (!ShrinkEvaluator.ShouldShrinkOnPush(
				policy,
				storage.AvailableCount,
				storage.Capacity))
			{
				return;
			}

			int evict = ShrinkEvaluator.ResolveEvictionCount(
				policy,
				storage.AvailableCount,
				storage.Capacity);

			EvictAvailable(evict);
		}

		/// <summary>
		/// Evicts up to <paramref name="count"/> available elements, disposing them
		/// per the policy's shrink-disposal setting. Physical removal is delegated
		/// to the storage's <see cref="IPoolStorage{T}.RemoveAvailable"/>.
		/// </summary>
		protected virtual void EvictAvailable(
			int count)
		{
			if (count <= 0)
				return;

			bool dispose = policy.ShrinkDisposal == EElementDisposal.DISPOSE;

			System.Action<T> onEvict = dispose
				? (System.Action<T>)DisposeElement
				: null;

			storage.RemoveAvailable(count, onEvict);
		}

		/// <summary>Disposes a single element if it supports cleanup/dispose.</summary>
		protected static void DisposeElement(
			T element)
		{
			if (element is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();

			if (element is System.IDisposable disposable)
				disposable.Dispose();
		}

		#endregion

		#region IResizable

		/// <inheritdoc/>
		public void Resize()
		{
			sync.Enter();

			try
			{
				int amount = GrowthResolver.Resolve(
					policy.Growth,
					storage.Capacity,
					policy.MaxCapacity);

				if (amount > 0)
					GrowStorage(amount);
			}
			finally
			{
				sync.Exit();
			}
		}

		#endregion

		#region INumericalResizable

		/// <inheritdoc/>
		public void Resize(
			int additionalAmount)
		{
			sync.Enter();

			try
			{
				int amount = additionalAmount;

				if (policy.MaxCapacity.HasValue)
				{
					int headroom = policy.MaxCapacity.Value - storage.Capacity;

					if (amount > headroom)
						amount = headroom < 0 ? 0 : headroom;
				}

				if (amount > 0)
					GrowStorage(amount);
			}
			finally
			{
				sync.Exit();
			}
		}

		#endregion

		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			sync.Enter();

			try
			{
				foreach (var element in storage.PushedElements)
				{
					if (element is ICleanuppable cleanuppable)
						cleanuppable.Cleanup();
				}
			}
			finally
			{
				sync.Exit();
			}
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			sync.Enter();

			try
			{
				foreach (var element in storage.PushedElements)
				{
					DisposeElement(element);
				}

				if (tracker != null)
				{
					foreach (var element in tracker.Popped)
					{
						DisposeElement(element);
					}
				}
			}
			finally
			{
				sync.Exit();
			}
		}

		#endregion
	}
}
