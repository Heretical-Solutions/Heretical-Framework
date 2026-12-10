using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;
using HereticalSolutions.Asynchronous;

using HereticalSolutions.ObjectPools.Builders;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Core pool behaviour, sync and async. Covers the V1 builder regressions
	/// (R2: build-step order; R3: async awaits; R4: callback order) and the
	/// cancellation regression (R9).
	/// </summary>
	public class CorePoolTests
	{
		private static int counter;

		private static int Allocate() => ++counter;

		private static PoolCore<int> BuildCore(
			PoolPolicy policy,
			IPoolStorage<int> storage = null)
		{
			var allocationContext = new AllocationContext<int>(
				default,
				Allocate,
				null);

			return new PoolCore<int>(
				storage ?? new StackStorage<int>(0),
				policy,
				allocationContext,
				NullSyncStrategy.Instance,
				null);
		}

		[Test]
		public void Pop_ExpandDrain_GrowsAndReturns()
		{
			counter = 0;

			var pool = BuildCore(PoolPolicy.Default);

			var a = pool.Pop();

			Assert.AreEqual(1, a);
		}

		[Test]
		public void Pop_ThrowDrain_ThrowsWhenEmpty()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.THROW)
				.Build();

			var pool = BuildCore(policy);

			Assert.Throws<PoolExhaustedException>(() => pool.Pop());
		}

		[Test]
		public void TryPop_Empty_ReturnsFalse()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.TRY_POP)
				.Build();

			var pool = BuildCore(policy);

			Assert.IsFalse(pool.TryPop(out _));
		}

		[Test]
		public void Push_ThenPop_ReturnsSameInstance()
		{
			counter = 0;

			var pool = BuildCore(PoolPolicy.Default);

			pool.Pop();

			pool.Push(42);

			Assert.AreEqual(42, pool.Pop());
		}

		[Test]
		public void Pop_MaxCapacityReached_FallsBackToThrow()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.EXPAND)
				.WithGrowth(GrowthRule.Fixed(2))
				.WithMaxCapacity(2)
				.OnMaxCapacity(EDrainResponse.THROW)
				.Build();

			var pool = BuildCore(policy);

			pool.Pop();
			pool.Pop();

			// Capacity (2) reached; OnMaxCapacity = THROW.
			Assert.Throws<PoolExhaustedException>(() => pool.Pop());
		}

		[Test]
		public void Pop_UnhandledArgument_LogsWarning()
		{
			var logger = new TestLogger();

			var allocationContext = new AllocationContext<int>(
				default,
				Allocate,
				null);

			var pool = new PoolCore<int>(
				new StackStorage<int>(0),
				PoolPolicy.Default,
				allocationContext,
				NullSyncStrategy.Instance,
				logger);

			pool.Pop(new IPoolPopArgument[] { new TestArgument() });

			Assert.IsTrue(logger.WarningCount > 0);
		}

		// R2 regression: initial and final build steps each run exactly once, in order.
		[Test]
		public void Builder_RunsInitialAndFinalSteps_ExactlyOnce_InOrder()
		{
			var order = new List<string>();

			var builder = new ObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance);

			builder.New()
				.WithAllocationDelegate(Allocate);

			builder.Context.InitialBuildSteps.Add(_ => order.Add("initial"));
			builder.Context.FinalBuildSteps.Add(_ => order.Add("final"));

			builder.Build();

			Assert.AreEqual(
				new[] { "initial", "final" },
				order.ToArray());
		}

		// R1 (post-build population): eager population grows the pool.
		[Test]
		public void Builder_EagerPopulation_PopulatesPool()
		{
			counter = 0;

			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(4))
				.WithPopulationTiming(EPopulationTiming.EAGER)
				.Build();

			var builder = new ObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance);

			var pool = builder.New()
				.WithPolicy(policy)
				.WithAllocationDelegate(Allocate)
				.Build();

			// 4 pre-allocated elements available without growth.
			Assert.IsTrue(pool.TryPop(out _));
			Assert.IsTrue(pool.TryPop(out _));
			Assert.IsTrue(pool.TryPop(out _));
			Assert.IsTrue(pool.TryPop(out _));
		}

		// R7: lazy population defers allocation.
		[Test]
		public void Builder_LazyPopulation_DoesNotPopulateUpfront()
		{
			counter = 0;

			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(4))
				.WithPopulationTiming(EPopulationTiming.LAZY)
				.WithDrainResponse(EDrainResponse.TRY_POP)
				.Build();

			var builder = new ObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance);

			var pool = builder.New()
				.WithPolicy(policy)
				.WithAllocationDelegate(Allocate)
				.Build();

			// Nothing allocated upfront; TryPop fails (no growth on TRY_POP).
			Assert.IsFalse(pool.TryPop(out _));
			Assert.AreEqual(0, counter);
		}

		[Test]
		public void Dispose_TrackPoppedOnDispose_DisposesPoppedElements()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.EXPAND)
				.TrackPoppedOnDispose()
				.Build();

			var allocationContext = new AllocationContext<DisposableElement>(
				default,
				() => new DisposableElement(),
				null);

			var pool = new PoolCore<DisposableElement>(
				new StackStorage<DisposableElement>(0),
				policy,
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			var element = pool.Pop(); // popped, not pushed back

			pool.Dispose();

			Assert.AreEqual(1, element.DisposeCount);
		}

		[Test]
		public void Dispose_WithoutTracking_DoesNotDisposePopped()
		{
			var allocationContext = new AllocationContext<DisposableElement>(
				default,
				() => new DisposableElement(),
				null);

			var pool = new PoolCore<DisposableElement>(
				new StackStorage<DisposableElement>(0),
				PoolPolicy.Default, // TrackPoppedOnDispose = false
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			var element = pool.Pop();

			pool.Dispose();

			Assert.AreEqual(0, element.DisposeCount);
		}

		// R9 regression: async cancellation is honoured.
		[Test]
		public void AsyncPop_Cancelled_ThrowsOperationCancelled()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT)
				.Build(isAsync: true);

			var allocationContext = new Allocations.Async.AsyncAllocationContext<int>(
				default,
				() => Task.FromResult(Allocate()),
				null);

			var pool = new AsyncPoolCore<int>(
				new StackStorage<int>(0),
				policy,
				allocationContext,
				new AsyncSemaphoreSyncStrategy(),
				null);

			var cts = new CancellationTokenSource();

			var asyncContext = new AsyncExecutionContext
			{
				CancellationToken = cts.Token,
			};

			cts.Cancel();

			// TaskCanceledException derives from OperationCanceledException; accept
			// either (the async core surfaces cancellation via the task).
			Assert.ThrowsAsync(
				Is.InstanceOf<OperationCanceledException>(),
				async () => await pool.Pop(asyncContext));
		}

		[Test]
		public async Task AsyncPop_WaitDrain_CompletesOnPush()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT)
				.Build(isAsync: true);

			var allocationContext = new Allocations.Async.AsyncAllocationContext<int>(
				default,
				() => Task.FromResult(Allocate()),
				null);

			var pool = new AsyncPoolCore<int>(
				new StackStorage<int>(0),
				policy,
				allocationContext,
				new AsyncSemaphoreSyncStrategy(),
				null);

			var asyncContext = new AsyncExecutionContext
			{
				CancellationToken = CancellationToken.None,
			};

			var popTask = pool.Pop(asyncContext);

			// Give the pop a moment to register as a waiter, then push.
			await Task.Delay(50);

			await pool.Push(99, asyncContext);

			var result = await popTask;

			Assert.AreEqual(99, result);
		}

		#region Test doubles

		private sealed class TestArgument : IPoolPopArgument
		{
		}

		private sealed class TestLogger : Logging.ILogger
		{
			public int WarningCount;

			public void Log(string message) { }

			public void LogWarning(string message) => WarningCount++;

			public void LogError(string message) { }

			public string FormatException(string message) => message;

			public Logging.ILogStatement Prepare() => null;

			public Logging.ILogStatement Prepare(Type sourceType) => null;

			public Logging.ILogStatement Prepare<TSource>() => null;

			public Logging.ILogStatement Prepare(Type sourceType, Logging.ESeverity severity) => null;

			public Logging.ILogStatement Prepare<TSource>(Logging.ESeverity severity) => null;
		}

		#endregion
	}
}
