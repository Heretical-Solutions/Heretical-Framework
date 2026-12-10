using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The async lease pool core. Mirrors <see cref="LeasePoolCore{T}"/> but honours
	/// the async tail's cancellation in value allocation and supports the
	/// <see cref="EDrainResponse.WAIT"/> drain via the inner async pool.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class AsyncLeasePoolCore<T>
		: IAsyncLeasePool<T>,
		  IAsyncLeasePoolInternal<T>,
		  LifetimeManagement.ICleanuppable,
		  System.IDisposable
	{
		protected readonly AsyncPoolCore<IAsyncPoolLease<T>> innerPool;

		protected readonly PoolPolicy policy;

		protected readonly IAsyncAllocationContext<IAsyncPoolLease<T>> leaseAllocationContext;

		protected readonly IAsyncAllocationContext<T> valueAllocationContext;

		protected readonly ISyncStrategy sync;

		protected readonly ILogger logger;

		private readonly Queue<IAsyncPoolLease<T>> checkoutOrder;

		private readonly Dictionary<IAsyncPoolLease<T>, long> lastUseTick;

		private long tickCounter;

		public AsyncLeasePoolCore(
			AsyncPoolCore<IAsyncPoolLease<T>> innerPool,
			PoolPolicy policy,
			IAsyncAllocationContext<IAsyncPoolLease<T>> leaseAllocationContext,
			IAsyncAllocationContext<T> valueAllocationContext,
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
				? new Queue<IAsyncPoolLease<T>>()
				: null;

			lastUseTick = recycleLru
				? new Dictionary<IAsyncPoolLease<T>, long>()
				: null;

			tickCounter = 0;
		}

		/// <summary>The pool's lifecycle policy.</summary>
		public PoolPolicy Policy => policy;

		#region IAsyncLeasePoolInternal

		/// <inheritdoc/>
		public IAsyncAllocationContext<IAsyncPoolLease<T>> LeaseAllocationContext => leaseAllocationContext;

		/// <inheritdoc/>
		public IAsyncAllocationContext<T> ValueAllocationContext => valueAllocationContext;

		#endregion

		#region IAsyncLeasePool

		/// <inheritdoc/>
		public async Task<IAsyncPoolLease<T>> Pop(
			AsyncExecutionContext asyncContext)
		{
			ThrowIfCancelled(asyncContext);

			// Fast path: an available lease exists.
			var (took, lease) = await innerPool.TryPop(asyncContext).ConfigureAwait(false);

			if (took)
			{
				await sync.EnterAsync(asyncContext).ConfigureAwait(false);

				try
				{
					await ActivateLeaseAsync(lease, asyncContext).ConfigureAwait(false);

					return lease;
				}
				finally
				{
					await sync.ExitAsync().ConfigureAwait(false);
				}
			}

			// Drain: recycle takes precedence over grow/wait.
			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				var recycled = TryRecycle();

				if (recycled != null)
					return recycled;
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}

			// Grow/wait path (inner pool manages its own synchronization).
			var popped = await innerPool.Pop(asyncContext).ConfigureAwait(false);

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				await ActivateLeaseAsync(popped, asyncContext).ConfigureAwait(false);

				return popped;
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}
		}

		/// <inheritdoc/>
		public async Task<IAsyncPoolLease<T>> Pop(
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
		{
			if (args != null && args.Length > 0)
			{
				logger?.LogWarning(
					$"AsyncLeasePoolCore<{typeof(T).Name}>.Pop: {args.Length} pop argument(s) supplied but the lease pool has no argument handlers. First: {args[0]?.GetType().Name}.");
			}

			return await Pop(asyncContext).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<(bool Success, IAsyncPoolLease<T> Value)> TryPop(
			AsyncExecutionContext asyncContext)
		{
			ThrowIfCancelled(asyncContext);

			var (took, lease) = await innerPool.TryPop(asyncContext).ConfigureAwait(false);

			if (!took)
				return (false, null);

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				await ActivateLeaseAsync(lease, asyncContext).ConfigureAwait(false);

				return (true, lease);
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}
		}

		/// <inheritdoc/>
		public async Task Push(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
		{
			if (lease == null)
				return;

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				var internalLease = RequireInternal(lease);

				if (lease.Status == EPoolLeaseStatus.PUSHED)
				{
					throw new DoublePushException(
						$"AsyncLeasePoolCore<{typeof(T).Name}>.Push: lease is already pushed.");
				}

				UntrackCheckout(lease);

				internalLease.SetStatus(EPoolLeaseStatus.PUSHED);
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}

			await innerPool.Push(lease, asyncContext).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<(bool Success, IAsyncPoolLease<T> Lease)> TryAdopt(
			T externalValue,
			AsyncExecutionContext asyncContext)
		{
			ThrowIfCancelled(asyncContext);

			var (found, lease, skipped) = await TakeUninitializedLeaseAsync(
				asyncContext)
				.ConfigureAwait(false);

			// Re-push skipped leases (they remain available, initialized).
			foreach (var s in skipped)
				await innerPool.Push(s, asyncContext).ConfigureAwait(false);

			if (!found)
				return (false, null);

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				lease.Value = externalValue;

				RequireInternal(lease).SetStatus(EPoolLeaseStatus.PUSHED);
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}

			// Return the adopted lease to the available set.
			await innerPool.Push(lease, asyncContext).ConfigureAwait(false);

			return (true, lease);
		}

		#endregion

		#region Lease lifecycle helpers

		private async Task ActivateLeaseAsync(
			IAsyncPoolLease<T> lease,
			AsyncExecutionContext asyncContext)
		{
			var internalLease = RequireInternal(lease);

			if (lease.Status == EPoolLeaseStatus.UNINITIALIZED)
			{
				T value = await valueAllocationContext
					.AllocationDelegate()
					.ConfigureAwait(false);

				lease.Value = value;

				if (valueAllocationContext.AllocationCallback != null)
				{
					await valueAllocationContext.AllocationCallback
						.OnAllocated(value, asyncContext)
						.ConfigureAwait(false);
				}
			}

			internalLease.SetStatus(EPoolLeaseStatus.POPPED);

			TrackCheckout(lease);
		}

		private void TrackCheckout(
			IAsyncPoolLease<T> lease)
		{
			if (checkoutOrder != null)
				checkoutOrder.Enqueue(lease);

			if (lastUseTick != null)
				lastUseTick[lease] = ++tickCounter;
		}

		private void UntrackCheckout(
			IAsyncPoolLease<T> lease)
		{
			if (lastUseTick != null)
				lastUseTick.Remove(lease);
		}

		private IAsyncPoolLease<T> TryRecycle()
		{
			if (checkoutOrder != null)
			{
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
				IAsyncPoolLease<T> oldest = null;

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
			IAsyncPoolLease<T> lease)
		{
			if (policy.ShrinkDisposal == EElementDisposal.DISPOSE)
			{
				if (lease.Value is LifetimeManagement.ICleanuppable cleanuppable)
					cleanuppable.Cleanup();

				if (lease.Value is System.IDisposable disposable)
					disposable.Dispose();
			}

			if (lastUseTick != null)
				lastUseTick[lease] = ++tickCounter;

			if (checkoutOrder != null)
				checkoutOrder.Enqueue(lease);
		}

		// Pops leases until an uninitialized one is found; skipped (initialized)
		// leases are collected in `skipped` for the caller to re-push. Awaits the
		// inner pool's async TryPop; the lease-level lock is NOT held during this
		// scan (the inner pool synchronizes its own storage).
		private async Task<(bool Found, IAsyncPoolLease<T> Lease, List<IAsyncPoolLease<T>> Skipped)>
			TakeUninitializedLeaseAsync(
				AsyncExecutionContext asyncContext)
		{
			var skipped = new List<IAsyncPoolLease<T>>();

			while (true)
			{
				var (took, candidate) = await innerPool
					.TryPop(asyncContext)
					.ConfigureAwait(false);

				if (!took)
					return (false, null, skipped);

				if (candidate.Status == EPoolLeaseStatus.UNINITIALIZED)
					return (true, candidate, skipped);

				skipped.Add(candidate);
			}
		}

		private static IAsyncPoolLeaseInternal<T> RequireInternal(
			IAsyncPoolLease<T> lease)
		{
			if (lease is IAsyncPoolLeaseInternal<T> internalLease)
				return internalLease;

			throw new ForeignElementException(
				$"AsyncLeasePoolCore<{typeof(T).Name}>: lease does not implement IAsyncPoolLeaseInternal (foreign lease).");
		}

		private static void ThrowIfCancelled(
			AsyncExecutionContext asyncContext)
		{
			if (asyncContext != null)
				asyncContext.CancellationToken.ThrowIfCancellationRequested();
		}

		#endregion

		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			innerPool.Cleanup();
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			innerPool.Dispose();
		}

		#endregion
	}
}
