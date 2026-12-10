using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;
using HereticalSolutions.Asynchronous;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Element-conservation regressions for the async pool's WAIT drain when a
	/// queued waiter's pop is canceled. A pushed element must never be dropped:
	/// it is delivered to the oldest live waiter, or stored (subject to the
	/// shrink policy) when no live waiter remains. Every case is deterministic —
	/// continuations are driven by awaiting the tasks under test, never by a
	/// timing delay.
	/// </summary>
	public class AsyncPoolCancellationTests
	{
		private static AsyncExecutionContext Clean() =>
			new AsyncExecutionContext { CancellationToken = CancellationToken.None };

		private static AsyncExecutionContext Cancelable(
			out CancellationTokenSource source)
		{
			source = new CancellationTokenSource();

			return new AsyncExecutionContext { CancellationToken = source.Token };
		}

		private static AsyncPoolCore<int> BuildWaitPool(
			ISyncStrategy sync = null,
			IPoolStorage<int> storage = null,
			PoolPolicy? policy = null)
		{
			var effectivePolicy = policy ?? new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT)
				.Build(isAsync: true);

			var allocationContext = new Allocations.Async.AsyncAllocationContext<int>(
				default,
				() => Task.FromResult(++counter),
				null);

			return new AsyncPoolCore<int>(
				storage ?? new StackStorage<int>(0),
				effectivePolicy,
				allocationContext,
				sync ?? NullSyncStrategy.Instance,
				null);
		}

		private static int TrackerCount(
			AsyncPoolCore<int> pool)
		{
			var field = typeof(AsyncPoolCore<int>).GetField(
				"tracker",
				BindingFlags.NonPublic | BindingFlags.Instance);

			var tracker = field.GetValue(pool);

			if (tracker == null)
				return 0;

			var count = tracker.GetType().GetProperty("Count");

			return (int)count.GetValue(tracker);
		}

		private static void AssertConserved(
			IReadOnlyCollection<int> entered,
			IEnumerable<int> delivered,
			LedgerStorage<int> storage)
		{
			var accounted = delivered
				.Concat(storage.Available)
				.Concat(storage.Evicted)
				.ToList();

			CollectionAssert.AllItemsAreUnique(
				accounted,
				"an element must be accounted for exactly once");

			CollectionAssert.AreEquivalent(
				entered,
				accounted,
				"every entered element must be delivered, stored, or evicted");
		}

		// (a) Cancel a queued waiter, then push: the element is stored, not lost.
		[Test]
		public async Task CancelThenPush_StoresTheElement_AndSurfacesCancellation()
		{
			counter = 0;

			var pool = BuildWaitPool();

			var waitContext = Cancelable(out var cts);

			var popTask = pool.Pop(waitContext);

			Assert.IsFalse(popTask.IsCompleted, "the waiter must be queued");

			cts.Cancel();

			await pool.Push(101, Clean());

			var (stored, value) = await pool.TryPop(Clean());

			Assert.IsTrue(stored, "a pushed element must never be dropped");
			Assert.AreEqual(101, value);

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask);
		}

		// (a) When every queued waiter is canceled, a push stores the element.
		[Test]
		public async Task AllWaitersCanceled_PushStoresTheElement()
		{
			counter = 0;

			var pool = BuildWaitPool();

			var ctx1 = Cancelable(out var cts1);
			var ctx2 = Cancelable(out var cts2);

			var popTask1 = pool.Pop(ctx1);
			var popTask2 = pool.Pop(ctx2);

			cts1.Cancel();
			cts2.Cancel();

			await pool.Push(202, Clean());

			var (stored, value) = await pool.TryPop(Clean());

			Assert.IsTrue(stored);
			Assert.AreEqual(202, value);

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask1);
			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask2);
		}

		// (b) Push-then-cancel: the push wins and the element reaches the waiter.
		[Test]
		public async Task PushThenCancel_DeliversTheElementToTheWaiter()
		{
			counter = 0;

			var pool = BuildWaitPool();

			var waitContext = Cancelable(out var cts);

			var popTask = pool.Pop(waitContext);

			await pool.Push(303, Clean());

			cts.Cancel();

			Assert.AreEqual(303, await popTask);

			var (stored, _) = await pool.TryPop(Clean());

			Assert.IsFalse(stored, "the element was delivered, not stored");
		}

		// (c) Cancellation observed by the push after the waiter was queued and
		// before its element is completed: the failed hand-off must not drop the
		// element. The sync hook injects the cancel deterministically at the
		// push's critical-section entry.
		[Test]
		public async Task CancelDuringPush_FailedHandOff_SurvivesExactlyOnce()
		{
			counter = 0;

			var hook = new HookSyncStrategy();

			var pool = BuildWaitPool(sync: hook);

			var waitContext = Cancelable(out var cts);

			var popTask = pool.Pop(waitContext);

			Assert.IsFalse(popTask.IsCompleted, "the waiter must be queued");

			hook.BeforeEnterAsync = () => cts.Cancel();

			await pool.Push(404, Clean());

			hook.BeforeEnterAsync = null;

			var (stored, value) = await pool.TryPop(Clean());

			Assert.IsTrue(stored, "the element must survive the failed hand-off");
			Assert.AreEqual(404, value);

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask);
		}

		// (d) N waiters, one canceled, M pushes: every pushed element is accounted
		// for exactly once and the live waiters receive distinct elements.
		[Test]
		public async Task MultipleWaiters_SomeCanceled_EveryElementAccountedForOnce()
		{
			counter = 0;

			var storage = new LedgerStorage<int>(0);

			var pool = BuildWaitPool(storage: storage);

			var ctx1 = Cancelable(out _);
			var ctx2 = Cancelable(out var cts2);
			var ctx3 = Cancelable(out _);

			var popTask1 = pool.Pop(ctx1);
			var popTask2 = pool.Pop(ctx2);
			var popTask3 = pool.Pop(ctx3);

			cts2.Cancel();

			var pushed = new[] { 501, 502, 503 };

			foreach (var element in pushed)
				await pool.Push(element, Clean());

			var delivered1 = await popTask1;
			var delivered3 = await popTask3;

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask2);

			var delivered = new[] { delivered1, delivered3 };

			Assert.AreEqual(
				2,
				delivered.Distinct().Count(),
				"live waiters must receive distinct elements");

			AssertConserved(pushed, delivered, storage);
		}

		// (e) Shrink-on-push combined with a canceled waiter: the element the
		// waiter can no longer take is stored, then evicted by the shrink policy,
		// and every element is accounted for exactly once.
		[Test]
		public async Task ShrinkOnPush_WithCanceledWaiter_EvictedElementsAccounted()
		{
			counter = 0;

			var storage = new LedgerStorage<int>(4);

			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT)
				.WithMinCapacity(0)
				.WithShrinkOnPushRatio(
					0.5f,
					EShrinkAmount.DOWN_TO_MIN,
					disposal: EElementDisposal.DROP)
				.Build(isAsync: true);

			var pool = BuildWaitPool(storage: storage, policy: policy);

			var waitContext = Cancelable(out var cts);

			var popTask = pool.Pop(waitContext);

			cts.Cancel();

			var pushed = new[] { 601, 602, 603 };

			foreach (var element in pushed)
				await pool.Push(element, Clean());

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask);

			AssertConserved(pushed, Array.Empty<int>(), storage);

			Assert.IsNotEmpty(
				storage.Evicted,
				"the shrink policy must account for evicted elements");
		}

		// (e) Growth canceled mid-allocation loop: the elements allocated before
		// cancellation are stored and stay accounted for; cancellation surfaces.
		[Test]
		public async Task GrowCanceledMidway_AllocatedElementsAccounted()
		{
			counter = 0;

			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.EXPAND)
				.WithGrowth(GrowthRule.Fixed(4))
				.Build();

			var cts = new CancellationTokenSource();

			int allocated = 0;

			var allocationContext =
				new Allocations.Async.AsyncAllocationContext<int>(
					default,
					() =>
					{
						var value = ++allocated;

						if (value == 2)
							cts.Cancel();

						return Task.FromResult(value);
					},
					null);

			var storage = new LedgerStorage<int>(0);

			var pool = new AsyncPoolCore<int>(
				storage,
				policy,
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			var context = new AsyncExecutionContext
			{
				CancellationToken = cts.Token,
			};

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await pool.Pop(context));

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				storage.Available.ToList(),
				"elements allocated before cancellation must remain stored");

			Assert.AreEqual(2, allocated);
		}

		// (f) Tracker balance. A stored push is a push (not a pop); an element
		// handed to a waiter is a pop. The canceled-waiter path must not mark a
		// dropped element as popped.
		[Test]
		public async Task TrackerBalance_StoredPushIsPushed_HandOffIsPopped()
		{
			counter = 0;

			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT)
				.TrackPoppedOnDispose()
				.Build(isAsync: true);

			var pool = BuildWaitPool(policy: policy);

			var waitContext = Cancelable(out var cts);

			var popTask = pool.Pop(waitContext);

			cts.Cancel();

			await pool.Push(701, Clean());

			Assert.AreEqual(
				0,
				TrackerCount(pool),
				"a stored element must not be tracked as popped");

			var (stored, value) = await pool.TryPop(Clean());

			Assert.IsTrue(stored);
			Assert.AreEqual(701, value);
			Assert.AreEqual(1, TrackerCount(pool));

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask);

			var livePool = BuildWaitPool(policy: policy);

			var livePop = livePool.Pop(Clean());

			await livePool.Push(702, Clean());

			Assert.AreEqual(702, await livePop);
			Assert.AreEqual(
				1,
				TrackerCount(livePool),
				"an element handed to a waiter must be tracked as popped, not pushed");
		}

		// (g) The canceled caller's own cancellation surfaces: no silent success,
		// no hang.
		[Test]
		public async Task CanceledCaller_ObservesCancellation()
		{
			counter = 0;

			var pool = BuildWaitPool();

			var waitContext = Cancelable(out var cts);

			var popTask = pool.Pop(waitContext);

			Assert.IsFalse(popTask.IsCompleted);

			cts.Cancel();

			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await popTask);
		}

		private static int counter;

		#region Test doubles

		/// <summary>
		/// A storage that records every available and evicted element, so a test
		/// can assert full element conservation independently of the pool.
		/// </summary>
		private sealed class LedgerStorage<T>
			: IPoolStorage<T>
		{
			private readonly List<T> available = new List<T>();

			private readonly List<T> evicted = new List<T>();

			private int capacity;

			public LedgerStorage(
				int initialCapacity)
			{
				capacity = initialCapacity;
			}

			public IReadOnlyList<T> Available => available;

			public IReadOnlyList<T> Evicted => evicted;

			public bool TryTake(
				out T element)
			{
				if (available.Count == 0)
				{
					element = default;

					return false;
				}

				element = available[0];

				available.RemoveAt(0);

				return true;
			}

			public void Add(
				T element)
			{
				available.Add(element);
			}

			public int AvailableCount => available.Count;

			public int Capacity => capacity;

			public void Grow(
				int additionalAmount,
				Func<T> allocationDelegate)
			{
				for (int i = 0; i < additionalAmount; i++)
					available.Add(allocationDelegate());

				capacity += additionalAmount;
			}

			public int RemoveAvailable(
				int maxCount,
				Action<T> onEvict)
			{
				int removed = 0;

				while (removed < maxCount && available.Count > 0)
				{
					var element = available[0];

					available.RemoveAt(0);

					onEvict?.Invoke(element);

					evicted.Add(element);

					removed++;
				}

				capacity -= removed;

				return removed;
			}

			public IEnumerable<T> PushedElements => available;
		}

		/// <summary>
		/// A no-op sync strategy whose async entry invokes an optional hook. Used
		/// to inject a cancellation deterministically into a push's critical
		/// section without a timing wait.
		/// </summary>
		private sealed class HookSyncStrategy
			: ISyncStrategy
		{
			public Action BeforeEnterAsync;

			public void Enter()
			{
			}

			public void Exit()
			{
			}

			public Task EnterAsync(
				AsyncExecutionContext asyncContext)
			{
				BeforeEnterAsync?.Invoke();

				return Task.CompletedTask;
			}

			public Task ExitAsync()
			{
				return Task.CompletedTask;
			}
		}

		#endregion
	}
}
