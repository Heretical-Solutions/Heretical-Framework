using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Concurrent.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Tests for the <c>Delegates.Concurrent</c> module: base behaviour
	/// through the shared contracts, cross-compatibility with plain
	/// types, deadlock-freedom (incl. the V1 AB-BA regression scenario),
	/// and single-threaded no-alloc verification.
	/// </summary>
	public class ConcurrentTests
	{
		private PublisherFactory plainPublisherFactory;

		private ConcurrentPublisherFactory concurrentPublisherFactory;

		private ConcurrentSubscriptionFactory concurrentSubscriptionFactory;

		private PooledConcurrentSubscriptionFactory pooledConcurrentSubscriptionFactory;

		private static int staticCounter;

		[SetUp]
		public void SetUp()
		{
			var poolFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			plainPublisherFactory = new PublisherFactory(
				poolFactory,
				bagFactory,
				null);

			concurrentPublisherFactory = new ConcurrentPublisherFactory(
				poolFactory,
				bagFactory,
				null);

			concurrentSubscriptionFactory = new ConcurrentSubscriptionFactory(null);

			pooledConcurrentSubscriptionFactory = new PooledConcurrentSubscriptionFactory(
				poolFactory,
				null);

			Interlocked.Exchange(ref staticCounter, 0);
		}

		private static void StaticHandlerNoArgs()
		{
			Interlocked.Increment(ref staticCounter);
		}

		private static void StaticHandlerSingleArg(
			int value)
		{
			Interlocked.Add(ref staticCounter, value);
		}

		#region Base behaviour through the shared contracts

		[Test]
		public void ConcurrentPinger_SubscribeThenPublish_HandlerInvoked()
		{
			var pinger = concurrentPublisherFactory.BuildPinger();

			var subscription = concurrentSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			Assert.IsTrue(subscription.Subscribe(pinger));
			Assert.IsTrue(subscription.Active);
			Assert.AreEqual(1, pinger.SubscriptionCount);

			pinger.Publish();

			Assert.AreEqual(1, staticCounter);

			Assert.IsTrue(subscription.Unsubscribe());
			Assert.IsFalse(subscription.Active);

			pinger.Publish();

			Assert.AreEqual(1, staticCounter);
		}

		[Test]
		public void ConcurrentBroadcasterSingleArg_ArgumentReceivedVerbatim()
		{
			var broadcaster = concurrentPublisherFactory.BuildBroadcasterSingleArg<int>();

			var subscription = concurrentSubscriptionFactory.BuildSubscriptionSingleArg<int>(
				StaticHandlerSingleArg);

			subscription.Subscribe(broadcaster);

			broadcaster.Publish(42);

			Assert.AreEqual(42, staticCounter);
		}

		[Test]
		public void ConcurrentBroadcasterTwoArgsAndThreeArgs_Work()
		{
			var broadcasterTwo = concurrentPublisherFactory.BuildBroadcasterTwoArgs<int, int>();

			int receivedTwo = 0;

			var subscriptionTwo = concurrentSubscriptionFactory.BuildSubscriptionTwoArgs<int, int>(
				(a, b) => receivedTwo = a + b);

			subscriptionTwo.Subscribe(broadcasterTwo);

			broadcasterTwo.Publish(1, 2);

			Assert.AreEqual(3, receivedTwo);

			var broadcasterThree = concurrentPublisherFactory.BuildBroadcasterThreeArgs<int, int, int>();

			int receivedThree = 0;

			var subscriptionThree = concurrentSubscriptionFactory.BuildSubscriptionThreeArgs<int, int, int>(
				(a, b, c) => receivedThree = a + b + c);

			subscriptionThree.Subscribe(broadcasterThree);

			broadcasterThree.Publish(1, 2, 3);

			Assert.AreEqual(6, receivedThree);
		}

		[Test]
		public void ConcurrentPinger_UnsubscribeAll_DeactivatesAll()
		{
			var pinger = concurrentPublisherFactory.BuildPinger();

			var subscriptionA = concurrentSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			var subscriptionB = concurrentSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			pinger.UnsubscribeAll();

			Assert.IsFalse(subscriptionA.Active);
			Assert.IsFalse(subscriptionB.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		#endregion

		#region Cross-compatibility

		[Test]
		public void ConcurrentSubscription_OnPlainPinger_Works()
		{
			var pinger = plainPublisherFactory.BuildPinger();

			var subscription = concurrentSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			Assert.IsTrue(subscription.Subscribe(pinger));

			pinger.Publish();

			Assert.AreEqual(1, staticCounter);

			Assert.IsTrue(subscription.Unsubscribe());

			pinger.Publish();

			Assert.AreEqual(1, staticCounter);
		}

		[Test]
		public void PlainSubscription_OnConcurrentPinger_Works()
		{
			var pinger = concurrentPublisherFactory.BuildPinger();

			var plainSubscriptionFactory = new SubscriptionFactory(null);

			var subscription = plainSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			Assert.IsTrue(subscription.Subscribe(pinger));

			pinger.Publish();

			Assert.AreEqual(1, staticCounter);

			Assert.IsTrue(subscription.Unsubscribe());
			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		#endregion

		#region Pooled concurrent subscriptions

		[Test]
		public void PooledConcurrentSubscription_RecycledOnDispose()
		{
			var subscriptionA = pooledConcurrentSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			subscriptionA.Dispose();

			var subscriptionB = pooledConcurrentSubscriptionFactory.BuildSubscriptionNoArgs(
				StaticHandlerNoArgs);

			Assert.AreSame(subscriptionA, subscriptionB);
		}

		#endregion

		#region Deadlock freedom

		[Test]
		public void UnsubscribeVsUnsubscribeAll_OnTwoThreads_NoDeadlock()
		{
			// V1's concurrent module could AB-BA-deadlock here
			// (subscription lock → publisher lock vs publisher lock →
			// subscription lock). The module enforces strict sub→pub ordering.
			for (int iteration = 0; iteration < 200; iteration++)
			{
				var pinger = concurrentPublisherFactory.BuildPinger();

				var subscription = concurrentSubscriptionFactory.BuildSubscriptionNoArgs(
					StaticHandlerNoArgs);

				subscription.Subscribe(pinger);

				var unsubscribeTask = Task.Run(
					() => subscription.Unsubscribe());

				var unsubscribeAllTask = Task.Run(
					() => pinger.UnsubscribeAll());

				bool completed = Task.WaitAll(
					new[] { unsubscribeTask, unsubscribeAllTask },
					TimeSpan.FromSeconds(20));

				Assert.IsTrue(
					completed,
					$"Deadlock suspected at iteration {iteration}");

				Assert.AreEqual(0, pinger.SubscriptionCount);
				Assert.IsFalse(subscription.Active);
			}
		}

		[Test]
		public void SameSubscriptionRacedBetweenTwoPublishers_ExactlyOneWins()
		{
			for (int iteration = 0; iteration < 100; iteration++)
			{
				var pingerA = concurrentPublisherFactory.BuildPinger();
				var pingerB = concurrentPublisherFactory.BuildPinger();

				var subscription = concurrentSubscriptionFactory.BuildSubscriptionNoArgs(
					StaticHandlerNoArgs);

				var subscribeA = Task.Run(
					() => subscription.Subscribe(pingerA));

				var subscribeB = Task.Run(
					() => subscription.Subscribe(pingerB));

				bool completed = Task.WaitAll(
					new[] { subscribeA, subscribeB },
					TimeSpan.FromSeconds(20));

				Assert.IsTrue(
					completed,
					$"Deadlock suspected at iteration {iteration}");

				int totalSubscriptions =
					pingerA.SubscriptionCount + pingerB.SubscriptionCount;

				Assert.AreEqual(
					1,
					totalSubscriptions,
					$"Exactly one publisher must hold the subscription (iteration {iteration})");
			}
		}

		[Test]
		public void ConcurrentHammer_NoDeadlock_ConsistentFinalState()
		{
			var broadcaster = concurrentPublisherFactory.BuildBroadcasterSingleArg<int>();

			const int PUBLISH_ITERATIONS_PER_THREAD = 1000;
			const int CHURN_ITERATIONS_PER_THREAD = 500;

			var tasks = new List<Task>();

			for (int p = 0; p < 2; p++)
			{
				tasks.Add(
					Task.Run(
						() =>
						{
							for (int i = 0; i < PUBLISH_ITERATIONS_PER_THREAD; i++)
							{
								broadcaster.Publish(1);
							}
						}));
			}

			for (int c = 0; c < 4; c++)
			{
				tasks.Add(
					Task.Run(
						() =>
						{
							for (int i = 0; i < CHURN_ITERATIONS_PER_THREAD; i++)
							{
								var subscription =
									pooledConcurrentSubscriptionFactory
										.BuildSubscriptionSingleArg<int>(
											StaticHandlerSingleArg);

								subscription.Subscribe(broadcaster);

								subscription.Unsubscribe();

								subscription.Dispose();
							}
						}));
			}

			bool completed = Task.WaitAll(
				tasks.ToArray(),
				TimeSpan.FromSeconds(120));

			Assert.IsTrue(completed, "Deadlock suspected during hammer test");

			broadcaster.UnsubscribeAll();

			Assert.AreEqual(0, broadcaster.SubscriptionCount);
		}

		#endregion

		#region No-alloc (single-threaded, uncontended locks)

		[Test]
		public void ConcurrentBroadcaster_PublishLoopSingleThreaded_ZeroAllocations()
		{
			var broadcaster = concurrentPublisherFactory.BuildBroadcasterSingleArg<int>();

			for (int i = 0; i < 8; i++)
			{
				var subscription = concurrentSubscriptionFactory.BuildSubscriptionSingleArg<int>(
					StaticHandlerSingleArg);

				subscription.Subscribe(broadcaster);
			}

			for (int i = 0; i < 100; i++)
			{
				broadcaster.Publish(1);
			}

			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < 1000; i++)
			{
				broadcaster.Publish(1);
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(
				0L,
				allocated,
				$"Concurrent publish loop (single-threaded) allocated {allocated} bytes");
		}

		#endregion
	}
}
