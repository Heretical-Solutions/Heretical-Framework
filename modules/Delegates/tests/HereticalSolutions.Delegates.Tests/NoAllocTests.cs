using System;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Matrix section 5: steady-state no-allocation verification via
	/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> deltas after
	/// warm-up. All handlers on the measured paths are static methods —
	/// capturing lambdas would allocate at subscription build time and are
	/// the user's responsibility (documented caveat), not measured here.
	/// </summary>
	public class NoAllocTests
	{
		private const int SUBSCRIBER_COUNT = 8;

		private const int WARMUP_ITERATIONS = 100;

		private const int MEASURED_ITERATIONS = 1000;

		private PublisherFactory publisherFactory;

		private SubscriptionFactory subscriptionFactory;

		private PooledSubscriptionFactory pooledSubscriptionFactory;

		private static long staticInvocationCounter;

		private static IPinger staticPinger;

		private static ISubscriptionNoArgs staticSubscriptionB;

		[SetUp]
		public void SetUp()
		{
			var poolFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			publisherFactory = new PublisherFactory(
				poolFactory,
				bagFactory,
				null);

			subscriptionFactory = new SubscriptionFactory(null);

			pooledSubscriptionFactory = new PooledSubscriptionFactory(
				poolFactory,
				null);

			staticInvocationCounter = 0;
		}

		[TearDown]
		public void TearDown()
		{
			staticPinger = null;

			staticSubscriptionB = null;
		}

		#region Static handlers (no closures on the measured paths)

		private static void StaticHandlerNoArgs()
		{
			staticInvocationCounter++;
		}

		private static void StaticHandlerSingleArg(
			int value)
		{
			staticInvocationCounter += value;
		}

		private static void StaticHandlerTwoArgs(
			int valueA,
			int valueB)
		{
			staticInvocationCounter += valueA + valueB;
		}

		private static void StaticHandlerThreeArgs(
			int valueA,
			int valueB,
			int valueC)
		{
			staticInvocationCounter += valueA + valueB + valueC;
		}

		private static void StaticHandlerUnsubAndResubB()
		{
			staticSubscriptionB.Unsubscribe();

			staticSubscriptionB.Subscribe(staticPinger);
		}

		#endregion

		[Test]
		public void Pinger_PublishLoop_ZeroAllocations()
		{
			var pinger = publisherFactory.BuildPinger();

			for (int i = 0; i < SUBSCRIBER_COUNT; i++)
			{
				var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
					StaticHandlerNoArgs);

				subscription.Subscribe(pinger);
			}

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				pinger.Publish();
			}

			long allocated = MeasureAllocatedBytes(
				() => pinger.Publish());

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop (arity 0, {SUBSCRIBER_COUNT} subscribers) allocated {allocated} bytes");
		}

		[Test]
		public void BroadcasterSingleArg_PublishLoop_ZeroAllocations()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			for (int i = 0; i < SUBSCRIBER_COUNT; i++)
			{
				var subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
					StaticHandlerSingleArg);

				subscription.Subscribe(broadcaster);
			}

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				broadcaster.Publish(1);
			}

			long allocated = MeasureAllocatedBytes(
				() => broadcaster.Publish(1));

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop (arity 1, int argument, {SUBSCRIBER_COUNT} subscribers) allocated {allocated} bytes — value-type arguments must not be boxed");
		}

		[Test]
		public void BroadcasterTwoArgs_PublishLoop_ZeroAllocations()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, int>();

			for (int i = 0; i < SUBSCRIBER_COUNT; i++)
			{
				var subscription = subscriptionFactory.BuildSubscriptionTwoArgs<int, int>(
					StaticHandlerTwoArgs);

				subscription.Subscribe(broadcaster);
			}

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				broadcaster.Publish(1, 2);
			}

			long allocated = MeasureAllocatedBytes(
				() => broadcaster.Publish(1, 2));

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop (arity 2, {SUBSCRIBER_COUNT} subscribers) allocated {allocated} bytes");
		}

		[Test]
		public void BroadcasterThreeArgs_PublishLoop_ZeroAllocations()
		{
			var broadcaster = publisherFactory.BuildBroadcasterThreeArgs<int, int, int>();

			for (int i = 0; i < SUBSCRIBER_COUNT; i++)
			{
				var subscription = subscriptionFactory.BuildSubscriptionThreeArgs<int, int, int>(
					StaticHandlerThreeArgs);

				subscription.Subscribe(broadcaster);
			}

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				broadcaster.Publish(1, 2, 3);
			}

			long allocated = MeasureAllocatedBytes(
				() => broadcaster.Publish(1, 2, 3));

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop (arity 3, {SUBSCRIBER_COUNT} subscribers) allocated {allocated} bytes");
		}

		[Test]
		public void PooledSubscriptions_SubscribeUnsubscribeChurn_ZeroAllocations()
		{
			var pinger = publisherFactory.BuildPinger();

			// Hoisted out of the measured region: this language version does not
			// cache static method-group conversions, so converting the handler on
			// every iteration would allocate the consumer-side delegate. Per the
			// fixture's documented caveat, handler-delegate allocation is the
			// user's responsibility and is not measured here.
			Action handler = StaticHandlerNoArgs;

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				var subscription = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
					handler);

				subscription.Subscribe(pinger);

				subscription.Unsubscribe();

				subscription.Dispose();
			}

			long allocated = MeasureAllocatedBytes(
				() =>
				{
					var subscription = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
						handler);

					subscription.Subscribe(pinger);

					subscription.Unsubscribe();

					subscription.Dispose();
				});

			Assert.AreEqual(
				0L,
				allocated,
				$"Pooled subscribe/unsubscribe churn allocated {allocated} bytes");
		}

		[Test]
		public void PublishLoop_WithMutationEveryIteration_ZeroAllocations()
		{
			var pinger = publisherFactory.BuildPinger();

			var subscriptionA = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerUnsubAndResubB);

			var subscriptionB = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			staticPinger = pinger;
			staticSubscriptionB = subscriptionB;

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				pinger.Publish();
			}

			long allocated = MeasureAllocatedBytes(
				() => pinger.Publish());

			Assert.AreEqual(
				0L,
				allocated,
				$"Publish loop with unsubscribe/re-subscribe every iteration allocated {allocated} bytes");
		}

		private static long MeasureAllocatedBytes(
			Action measuredRegion)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				measuredRegion();
			}

			return GC.GetAllocatedBytesForCurrentThread() - before;
		}
	}
}
