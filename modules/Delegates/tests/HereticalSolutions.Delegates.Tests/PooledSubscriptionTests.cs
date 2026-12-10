using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Matrix section 4: pool-backed subscriptions from
	/// <see cref="PooledSubscriptionFactory"/> — recycling, disposal of active
	/// subscriptions, and churn behaviour.
	/// </summary>
	public class PooledSubscriptionTests
	{
		private PublisherFactory publisherFactory;

		private PooledSubscriptionFactory pooledSubscriptionFactory;

		[SetUp]
		public void SetUp()
		{
			var poolFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			publisherFactory = new PublisherFactory(
				poolFactory,
				bagFactory,
				null);

			pooledSubscriptionFactory = new PooledSubscriptionFactory(
				poolFactory,
				null);
		}

		[Test]
		public void DisposedSubscription_IsRecycled_OldHandlerNeverFires()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationsA = 0;
			int invocationsB = 0;

			var subscriptionA = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationsA++);

			subscriptionA.Subscribe(pinger);

			pinger.Publish();

			Assert.AreEqual(1, invocationsA);

			subscriptionA.Dispose();

			// The disposed instance is back in the pool; the next build
			// recycles it (LIFO) and rebinds it to the new handler.
			var subscriptionB = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationsB++);

			Assert.AreSame(subscriptionA, subscriptionB);

			subscriptionB.Subscribe(pinger);

			pinger.Publish();

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(1, invocationsB);
		}

		[Test]
		public void DisposeActiveSubscription_UnsubscribesBeforeRecycle()
		{
			var pinger = publisherFactory.BuildPinger();

			var subscription = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			subscription.Subscribe(pinger);

			Assert.AreEqual(1, pinger.SubscriptionCount);

			subscription.Dispose();

			Assert.IsFalse(subscription.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);

			// The recycled instance is fully functional.
			var recycled = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			Assert.IsTrue(recycled.Subscribe(pinger));
			Assert.AreEqual(1, pinger.SubscriptionCount);
		}

		[Test]
		public void CleanupSubscription_ReturnsItToPool()
		{
			var subscriptionA = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			subscriptionA.Cleanup();

			var subscriptionB = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			Assert.AreSame(subscriptionA, subscriptionB);
		}

		[Test]
		public void DoubleDispose_ReturnsToPoolOnlyOnce()
		{
			var subscriptionA = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			subscriptionA.Dispose();
			subscriptionA.Dispose();

			// Two subsequent builds must yield two distinct instances:
			// the recycled one and a fresh one.
			var subscriptionB = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			var subscriptionC = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			Assert.AreSame(subscriptionA, subscriptionB);
			Assert.AreNotSame(subscriptionB, subscriptionC);
		}

		[Test]
		public void Churn_BuildDisposeCycles_FinalStateCorrect()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocations = 0;

			for (int i = 0; i < 100; i++)
			{
				var subscription = pooledSubscriptionFactory.BuildSubscriptionNoArgs(
					() => invocations++);

				subscription.Subscribe(pinger);

				pinger.Publish();

				subscription.Dispose();
			}

			Assert.AreEqual(100, invocations);
			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		[Test]
		public void PooledSingleArgSubscription_RecycleKeepsTypeSafety()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int receivedA = 0;
			int receivedB = 0;

			var subscriptionA = pooledSubscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => receivedA = value);

			subscriptionA.Subscribe(broadcaster);

			broadcaster.Publish(1);

			subscriptionA.Dispose();

			var subscriptionB = pooledSubscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => receivedB = value);

			Assert.AreSame(subscriptionA, subscriptionB);

			subscriptionB.Subscribe(broadcaster);

			broadcaster.Publish(2);

			Assert.AreEqual(1, receivedA);
			Assert.AreEqual(2, receivedB);
		}
	}
}
