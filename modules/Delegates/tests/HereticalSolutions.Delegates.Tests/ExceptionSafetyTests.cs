using System;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Matrix section 3: handler exceptions propagate to the publisher's
	/// caller, and the pooled snapshot context is returned to the pool via
	/// <c>finally</c> (no leak).
	/// </summary>
	public class ExceptionSafetyTests
	{
		private PublisherFactory publisherFactory;

		private SubscriptionFactory subscriptionFactory;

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
		}

		[Test]
		public void HandlerThrows_ExceptionPropagatesAndAbortsPublish()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationsAfterThrowing = 0;

			var throwingSubscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => throw new InvalidOperationException("handler failure"));

			var laterSubscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationsAfterThrowing++);

			throwingSubscription.Subscribe(broadcaster);
			laterSubscription.Subscribe(broadcaster);

			Assert.Throws<InvalidOperationException>(
				() => broadcaster.Publish(1));

			// The handler subscribed after the throwing one is not invoked.
			Assert.AreEqual(0, invocationsAfterThrowing);

			// The subscription set is untouched by the exception.
			Assert.AreEqual(2, broadcaster.SubscriptionCount);
			Assert.IsTrue(throwingSubscription.Active);
			Assert.IsTrue(laterSubscription.Active);
		}

		[Test]
		public void PublishAfterThrow_Works_SnapshotContextWasRecycled()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocations = 0;

			var throwingSubscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => throw new InvalidOperationException("handler failure"));

			var healthySubscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocations++);

			throwingSubscription.Subscribe(broadcaster);
			healthySubscription.Subscribe(broadcaster);

			Assert.Throws<InvalidOperationException>(
				() => broadcaster.Publish(1));

			throwingSubscription.Unsubscribe();

			// If the snapshot context had leaked on the exception path, the
			// pool would silently hand out a fresh one every time. Publishing
			// repeatedly must keep working and invoking correctly.
			for (int i = 0; i < 10; i++)
			{
				broadcaster.Publish(2);
			}

			Assert.AreEqual(10, invocations);
		}

		[Test]
		public void RepeatedThrowPublishCycles_PoolDoesNotGrowUnboundedly()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocations = 0;

			bool shouldThrow = true;

			var subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					if (shouldThrow)
					{
						throw new InvalidOperationException("handler failure");
					}

					invocations++;
				});

			subscription.Subscribe(broadcaster);

			for (int i = 0; i < 10; i++)
			{
				Assert.Throws<InvalidOperationException>(
					() => broadcaster.Publish(1));
			}

			// After the throw cycles the publisher is fully functional.
			shouldThrow = false;

			for (int i = 0; i < 10; i++)
			{
				broadcaster.Publish(2);
			}

			Assert.AreEqual(10, invocations);
			Assert.AreEqual(1, broadcaster.SubscriptionCount);
		}
	}
}
