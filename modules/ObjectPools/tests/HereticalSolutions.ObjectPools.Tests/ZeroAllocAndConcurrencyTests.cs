using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Zero-allocation hot-path verification (mirroring ProceduralEnumsV2 M5) and
	/// concurrency tests for the sync strategies.
	/// </summary>
	public class ZeroAllocAndConcurrencyTests
	{
		private const int TIMEOUT_MS = 30000;

		[Test]
		public void PopPush_ExpandDrain_ZeroAllocAfterWarmup()
		{
			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(16))
				.WithDrainResponse(EDrainResponse.EXPAND)
				.Build();

			var allocationContext = new AllocationContext<object>(
				default,
				() => new object(),
				null);

			var pool = new PoolCore<object>(
				new StackStorage<object>(16),
				policy,
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			// Populate.
			pool.Resize(16);

			// Warm up.
			for (int i = 0; i < 100; i++)
			{
				var e = pool.Pop();

				pool.Push(e);
			}

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < 1000; i++)
			{
				var e = pool.Pop();

				pool.Push(e);
			}

			long after = GC.GetAllocatedBytesForCurrentThread();

			Assert.AreEqual(0, after - before, "Pop/Push allocated on the hot path.");
		}

		[Test]
		public void LockSyncStrategy_ConcurrentPopPush_NoElementIssuedTwice()
		{
			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(0))
				.WithDrainResponse(EDrainResponse.EXPAND)
				.WithGrowth(GrowthRule.Fixed(8))
				.Build();

			int counter = 0;

			var allocationContext = new AllocationContext<int>(
				default,
				() => Interlocked.Increment(ref counter),
				null);

			var pool = new PoolCore<int>(
				new StackStorage<int>(0),
				policy,
				allocationContext,
				new LockSyncStrategy(),
				null);

			pool.Resize(64);

			// Per-element hold counters. The pool's lock guarantees an element is
			// not re-issued until pushed, so a correctly-synchronised pool keeps
			// each element's hold count at exactly 1 between a Pop and its matching
			// Push. We increment right after Pop and decrement right before Push;
			// a count above 1 means the pool handed the same element out twice.
			var holdCount = new ConcurrentDictionary<int, int>();

			int threadCount = 8;

			int opsPerThread = 500;

			Parallel.For(0, threadCount, _ =>
			{
				for (int i = 0; i < opsPerThread; i++)
				{
					var element = pool.Pop();

					int held = holdCount.AddOrUpdate(element, 1, (k, v) => v + 1);

					Assert.AreEqual(
						1,
						held,
						$"Element {element} held by {held} threads concurrently.");

					holdCount.AddOrUpdate(element, 0, (k, v) => v - 1);

					pool.Push(element);
				}
			});
		}

		[Test]
		public async Task AsyncSemaphore_ConcurrentPopPush_Consistent()
		{
			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(0))
				.WithDrainResponse(EDrainResponse.EXPAND)
				.WithGrowth(GrowthRule.Fixed(8))
				.Build(isAsync: true);

			int counter = 0;

			var allocationContext = new Allocations.Async.AsyncAllocationContext<int>(
				default,
				() => Task.FromResult(Interlocked.Increment(ref counter)),
				null);

			// Pre-populate the storage directly (AsyncPoolCore has no Resize; growth
			// happens on drain).
			var storage = new StackStorage<int>(64);

			storage.Grow(64, () => Interlocked.Increment(ref counter));

			var pool = new AsyncPoolCore<int>(
				storage,
				policy,
				allocationContext,
				new AsyncSemaphoreSyncStrategy(),
				null);

			var asyncContext = new Asynchronous.AsyncExecutionContext
			{
				CancellationToken = CancellationToken.None,
			};

			var holdCount = new ConcurrentDictionary<int, int>();

			var tasks = new Task[8];

			for (int t = 0; t < tasks.Length; t++)
			{
				tasks[t] = Task.Run(async () =>
				{
					for (int i = 0; i < 500; i++)
					{
						var element = await pool.Pop(asyncContext);

						int held = holdCount.AddOrUpdate(element, 1, (k, v) => v + 1);

						Assert.AreEqual(
							1,
							held,
							$"Element {element} held by {held} threads concurrently.");

						holdCount.AddOrUpdate(element, 0, (k, v) => v - 1);

						await pool.Push(element, asyncContext);
					}
				});
			}

			await Task.WhenAll(tasks);
		}
	}
}
