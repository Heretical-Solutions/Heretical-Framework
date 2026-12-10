using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The single async pool core. Mirrors <see cref="PoolCore{T}"/> but honours
	/// the async tail's cancellation in allocation loops and in the
	/// <see cref="EDrainResponse.WAIT"/> drain policy, which suspends a pop until
	/// another element is pushed (FIFO wait-queue).
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public class AsyncPoolCore<T>
		: IAsyncPool<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		protected readonly IPoolStorage<T> storage;

		protected readonly PoolPolicy policy;

		protected readonly IAsyncAllocationContext<T> allocationContext;

		protected readonly ISyncStrategy sync;

		protected readonly ILogger logger;

		private readonly IDrainStrategy drain;

		private readonly PoppedElementTracker<T> tracker;

		// FIFO queue of waiters for the WAIT drain policy.
		private readonly Queue<TaskCompletionSource<T>> waiters;

		public AsyncPoolCore(
			IPoolStorage<T> storage,
			PoolPolicy policy,
			IAsyncAllocationContext<T> allocationContext,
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

			waiters = policy.DrainResponse == EDrainResponse.WAIT
				? new Queue<TaskCompletionSource<T>>()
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

				case EDrainResponse.WAIT:
				case EDrainResponse.TRY_POP:
				case EDrainResponse.THROW:
				default:
					// WAIT is handled by a dedicated path in PopOnDrainAsync; the
					// strategy object only covers grow/fail.
					return FailDrainStrategy.Instance;
			}
		}

		#region IAsyncPool

		/// <inheritdoc/>
		public async Task<T> Pop(
			AsyncExecutionContext asyncContext)
		{
			ThrowIfCancelled(asyncContext);

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				if (storage.TryTake(out var element))
				{
					tracker?.OnPopped(element);

					return element;
				}
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}

			return await PopOnDrainAsync(asyncContext).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<T> Pop(
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
		{
			if (args != null && args.Length > 0)
			{
				logger?.LogWarning(
					$"AsyncPoolCore<{typeof(T).Name}>.Pop: {args.Length} pop argument(s) supplied but the base pool has no argument handlers. First: {args[0]?.GetType().Name}.");
			}

			return await Pop(asyncContext).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<(bool Success, T Value)> TryPop(
			AsyncExecutionContext asyncContext)
		{
			ThrowIfCancelled(asyncContext);

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				if (storage.TryTake(out var element))
				{
					tracker?.OnPopped(element);

					return (true, element);
				}

				return (false, default);
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}
		}

		/// <inheritdoc/>
		public async Task Push(
			T element,
			AsyncExecutionContext asyncContext)
		{
			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				// If a waiter is queued, hand the element directly to the oldest
				// live waiter instead of storing it.
				if (waiters != null)
				{
					// A waiter whose pop was canceled stays in the queue and can
					// no longer accept a result: TrySetResult returns false.
					// Skip every such waiter so the element is never dropped, and
					// store it when no live waiter remains.
					while (waiters.Count > 0)
					{
						var waiter = waiters.Dequeue();

						if (!waiter.TrySetResult(element))
							continue;

						tracker?.OnPopped(element);

						return;
					}
				}

				storage.Add(element);

				tracker?.OnPushed(element);

				TryShrinkOnPush();
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}
		}

		#endregion

		#region Drain / grow / shrink

		private async Task<T> PopOnDrainAsync(
			AsyncExecutionContext asyncContext)
		{
			// WAIT drain: enqueue a waiter and suspend until a push completes it.
			if (policy.DrainResponse == EDrainResponse.WAIT)
			{
				return await WaitForPushAsync(asyncContext).ConfigureAwait(false);
			}

			int growAmount;

			EDrainOutcome outcome;

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				outcome = drain.Resolve(
					policy,
					storage.Capacity,
					out growAmount,
					logger);
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}

			if (outcome == EDrainOutcome.GROW_AND_RETRY && growAmount > 0)
			{
				await GrowStorageAsync(growAmount, asyncContext).ConfigureAwait(false);

				await sync.EnterAsync(asyncContext).ConfigureAwait(false);

				try
				{
					if (storage.TryTake(out var element))
					{
						tracker?.OnPopped(element);

						return element;
					}
				}
				finally
				{
					await sync.ExitAsync().ConfigureAwait(false);
				}
			}

			throw new PoolExhaustedException(
				$"AsyncPoolCore<{typeof(T).Name}>.Pop: no element available and drain policy '{policy.DrainResponse}' did not yield one.");
		}

		private async Task<T> WaitForPushAsync(
			AsyncExecutionContext asyncContext)
		{
			var token = asyncContext != null
				? asyncContext.CancellationToken
				: CancellationToken.None;

			var tcs = new TaskCompletionSource<T>(
				TaskCreationOptions.RunContinuationsAsynchronously);

			await sync.EnterAsync(asyncContext).ConfigureAwait(false);

			try
			{
				// Re-check under the lock: an element may have been pushed between
				// the initial (failed) take and now.
				if (storage.TryTake(out var element))
				{
					tracker?.OnPopped(element);

					return element;
				}

				waiters.Enqueue(tcs);
			}
			finally
			{
				await sync.ExitAsync().ConfigureAwait(false);
			}

			// Register cancellation so the suspended pop observes it. The canceled
			// waiter stays queued and is skipped (and removed) when a push next
			// reaches it, so a pushed element is redelivered or stored, never lost.
			if (token.CanBeCanceled)
			{
				using (token.Register(() => tcs.TrySetCanceled(token)))
				{
					return await tcs.Task.ConfigureAwait(false);
				}
			}

			return await tcs.Task.ConfigureAwait(false);
		}

		private async Task GrowStorageAsync(
			int additionalAmount,
			AsyncExecutionContext asyncContext)
		{
			var token = asyncContext != null
				? asyncContext.CancellationToken
				: CancellationToken.None;

			for (int i = 0; i < additionalAmount; i++)
			{
				token.ThrowIfCancellationRequested();

				T value = await allocationContext
					.AllocationDelegate()
					.ConfigureAwait(false);

				if (allocationContext.AllocationCallback != null)
				{
					await allocationContext.AllocationCallback
						.OnAllocated(value, asyncContext)
						.ConfigureAwait(false);
				}

				await sync.EnterAsync(asyncContext).ConfigureAwait(false);

				try
				{
					storage.Add(value);
				}
				finally
				{
					await sync.ExitAsync().ConfigureAwait(false);
				}
			}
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

			if (evict <= 0)
				return;

			bool dispose = policy.ShrinkDisposal == EElementDisposal.DISPOSE;

			System.Action<T> onEvict = dispose
				? (System.Action<T>)DisposeElement
				: null;

			storage.RemoveAvailable(evict, onEvict);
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
