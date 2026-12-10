using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The sync lease pool core. Wraps a <see cref="PoolCore{T}"/> of leases and
	/// adds: lifecycle status transitions, lazy/eager value initialisation,
	/// adoption of foreign values (<see cref="TryAdopt"/>), and the lease-only
	/// recycle drain strategies (<see cref="EDrainResponse.RECYCLE_OLDEST"/> /
	/// <see cref="EDrainResponse.RECYCLE_LRU"/>).
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class LeasePoolCore<T>
		: ILeasePool<T>,
		  ILeasePoolInternal<T>,
		  IResizable,
		  INumericalResizable,
		  LifetimeManagement.ICleanuppable,
		  System.IDisposable
	{
		// Inner pool of leases (storage + grow/shrink/dispose of the wrappers).
		protected readonly PoolCore<IPoolLease<T>> innerPool;

		protected readonly PoolPolicy policy;

		protected readonly IAllocationContext<IPoolLease<T>> leaseAllocationContext;

		protected readonly IAllocationContext<T> valueAllocationContext;

		protected readonly ISyncStrategy sync;

		protected readonly ILogger logger;

		// Recycle bookkeeping (allocated only when a recycle drain is configured).
		private readonly Queue<IPoolLease<T>> checkoutOrder;   // RECYCLE_OLDEST
		private readonly Dictionary<IPoolLease<T>, long> lastUseTick; // RECYCLE_LRU
		private long tickCounter;

		public LeasePoolCore(
			PoolCore<IPoolLease<T>> innerPool,
			PoolPolicy policy,
			IAllocationContext<IPoolLease<T>> leaseAllocationContext,
			IAllocationContext<T> valueAllocationContext,
			ISyncStrategy sync,
			ILogger logger)
		{
			this.innerPool = innerPool;
			this.policy = policy;
			this.leaseAllocationContext = leaseAllocationContext;
			this.valueAllocationContext = valueAllocationContext;
			this.sync = sync;
			this.logger = logger;

			bool recycleOldest = policy.DrainResponse == EDrainResponse.RECYCLE_OLDEST;
			bool recycleLru = policy.DrainResponse == EDrainResponse.RECYCLE_LRU;

			checkoutOrder = recycleOldest
				? new Queue<IPoolLease<T>>()
				: null;

			lastUseTick = recycleLru
				? new Dictionary<IPoolLease<T>, long>()
				: null;

			tickCounter = 0;
		}

		/// <summary>The pool's lifecycle policy.</summary>
		public PoolPolicy Policy => policy;

		#region ILeasePoolInternal

		/// <inheritdoc/>
		public IAllocationContext<IPoolLease<T>> LeaseAllocationContext => leaseAllocationContext;

		/// <inheritdoc/>
		public IAllocationContext<T> ValueAllocationContext => valueAllocationContext;

		#endregion

		#region ILeasePool

		/// <inheritdoc/>
		public IPoolLease<T> Pop()
		{
			sync.Enter();

			try
			{
				// Fast path: an available lease exists.
				if (innerPool.TryPop(out var lease))
				{
					ActivateLease(lease);

					return lease;
				}

				// Drain: no available lease. Recycle drain takes precedence over
				// the inner pool's grow/fail behaviour.
				var recycled = TryRecycle();

				if (recycled != null)
					return recycled;

				// Fall through to the inner pool's drain (grow/throw per policy).
				lease = innerPool.Pop();

				ActivateLease(lease);

				return lease;
			}
			finally
			{
				sync.Exit();
			}
		}

		/// <inheritdoc/>
		public IPoolLease<T> Pop(
			IPoolPopArgument[] args)
		{
			if (args != null && args.Length > 0)
			{
				logger?.LogWarning(
					$"LeasePoolCore<{typeof(T).Name}>.Pop: {args.Length} pop argument(s) supplied but the lease pool has no argument handlers. First: {args[0]?.GetType().Name}.");
			}

			return Pop();
		}

		/// <inheritdoc/>
		public bool TryPop(
			out IPoolLease<T> lease)
		{
			sync.Enter();

			try
			{
				if (innerPool.TryPop(out lease))
				{
					ActivateLease(lease);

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
			IPoolLease<T> lease)
		{
			if (lease == null)
				return;

			sync.Enter();

			try
			{
				var internalLease = RequireInternal(lease);

				if (lease.Status == EPoolLeaseStatus.PUSHED)
				{
					throw new DoublePushException(
						$"LeasePoolCore<{typeof(T).Name}>.Push: lease is already pushed.");
				}

				UntrackCheckout(lease);

				internalLease.SetStatus(EPoolLeaseStatus.PUSHED);

				innerPool.Push(lease);
			}
			finally
			{
				sync.Exit();
			}
		}

		/// <inheritdoc/>
		public bool TryAdopt(
			T externalValue,
			out IPoolLease<T> lease)
		{
			sync.Enter();

			try
			{
				// Find a pushed lease whose value was never allocated.
				if (!TryTakeUninitializedLease(out lease))
					return false;

				lease.Value = externalValue;

				// Adopted value is immediately available (pushed).
				RequireInternal(lease).SetStatus(EPoolLeaseStatus.PUSHED);

				// Return it to the available set.
				innerPool.Push(lease);

				return true;
			}
			finally
			{
				sync.Exit();
			}
		}

		#endregion

		#region Lease lifecycle helpers

		/// <summary>
		/// Prepares a freshly-popped lease for return: lazy-allocates its value if
		/// needed, sets status to POPPED, and tracks checkout for recycle policies.
		/// Caller must hold the sync lock.
		/// </summary>
		protected void ActivateLease(
			IPoolLease<T> lease)
		{
			var internalLease = RequireInternal(lease);

			if (lease.Status == EPoolLeaseStatus.UNINITIALIZED)
			{
				lease.Value = valueAllocationContext.AllocationDelegate();

				valueAllocationContext.AllocationCallback?.OnAllocated(lease.Value);
			}

			internalLease.SetStatus(EPoolLeaseStatus.POPPED);

			TrackCheckout(lease);
		}

		private void TrackCheckout(
			IPoolLease<T> lease)
		{
			if (checkoutOrder != null)
				checkoutOrder.Enqueue(lease);

			if (lastUseTick != null)
				lastUseTick[lease] = ++tickCounter;
		}

		private void UntrackCheckout(
			IPoolLease<T> lease)
		{
			// checkoutOrder entries are removed lazily in TryRecycle (stale
			// entries are skipped). lastUseTick is removed eagerly.
			if (lastUseTick != null)
				lastUseTick.Remove(lease);
		}

		private IPoolLease<T> TryRecycle()
		{
			if (checkoutOrder != null)
			{
				// Skip stale entries (already pushed back).
				while (checkoutOrder.Count > 0)
				{
					var candidate = checkoutOrder.Dequeue();

					if (candidate.Status == EPoolLeaseStatus.POPPED)
					{
						RecycleLease(candidate);

						return candidate;
					}
				}
			}

			if (lastUseTick != null)
			{
				IPoolLease<T> oldest = null;

				long oldestTick = long.MaxValue;

				foreach (var kvp in lastUseTick)
				{
					if (kvp.Key.Status == EPoolLeaseStatus.POPPED
						&& kvp.Value < oldestTick)
					{
						oldest = kvp.Key;

						oldestTick = kvp.Value;
					}
				}

				if (oldest != null)
				{
					lastUseTick.Remove(oldest);

					RecycleLease(oldest);

					return oldest;
				}
			}

			return null;
		}

		private void RecycleLease(
			IPoolLease<T> lease)
		{
			// Run the eviction hook on the recycled value, then re-issue the lease.
			if (policy.ShrinkDisposal == EElementDisposal.DISPOSE)
			{
				if (lease.Value is LifetimeManagement.ICleanuppable cleanuppable)
					cleanuppable.Cleanup();

				if (lease.Value is System.IDisposable disposable)
					disposable.Dispose();
			}

			// Re-stamp for LRU so a just-recycled lease is not immediately
			// re-recycled.
			if (lastUseTick != null)
				lastUseTick[lease] = ++tickCounter;

			if (checkoutOrder != null)
				checkoutOrder.Enqueue(lease);

			// Status stays POPPED (it is being re-issued as a pop).
		}

		private bool TryTakeUninitializedLease(
			out IPoolLease<T> lease)
		{
			// Scan the available leases for one whose value was never allocated.
			// We take leases from the inner pool until we find an uninitialized
			// one, re-pushing the initialized ones. Cold path (adoption).
			var skipped = new List<IPoolLease<T>>();

			try
			{
				while (innerPool.TryPop(out var candidate))
				{
					if (candidate.Status == EPoolLeaseStatus.UNINITIALIZED)
					{
						lease = candidate;

						return true;
					}

					skipped.Add(candidate);
				}

				lease = null;

				return false;
			}
			finally
			{
				foreach (var s in skipped)
					innerPool.Push(s);
			}
		}

		private static IPoolLeaseInternal<T> RequireInternal(
			IPoolLease<T> lease)
		{
			if (lease is IPoolLeaseInternal<T> internalLease)
				return internalLease;

			throw new ForeignElementException(
				$"LeasePoolCore<{typeof(T).Name}>: lease does not implement IPoolLeaseInternal (foreign lease).");
		}

		#endregion

		#region IResizable

		/// <inheritdoc/>
		public void Resize()
		{
			sync.Enter();

			try
			{
				innerPool.Resize();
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
				innerPool.Resize(additionalAmount);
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
				innerPool.Cleanup();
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
				innerPool.Dispose();
			}
			finally
			{
				sync.Exit();
			}
		}

		#endregion
	}
}
