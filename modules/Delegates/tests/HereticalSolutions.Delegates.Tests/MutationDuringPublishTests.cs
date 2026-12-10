using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Matrix section 2: mutation of the subscription set during an ongoing
	/// publish. Pins the snapshot-copy semantics documented in the root plan.
	/// </summary>
	public class MutationDuringPublishTests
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
		public void HandlerUnsubscribesLaterHandler_LatterSkippedThisPass()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationsA = 0;
			int invocationsB = 0;

			ISubscriptionSingleArg<int> subscriptionB = null;

			var subscriptionA = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					invocationsA++;

					subscriptionB.Unsubscribe();
				});

			subscriptionB = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationsB++);

			subscriptionA.Subscribe(broadcaster);
			subscriptionB.Subscribe(broadcaster);

			// A runs first and unsubscribes B: B's pending invocation in this
			// pass is skipped because Active is already false.
			broadcaster.Publish(1);

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(0, invocationsB);

			// B stays unsubscribed.
			broadcaster.Publish(2);

			Assert.AreEqual(2, invocationsA);
			Assert.AreEqual(0, invocationsB);
		}

		[Test]
		public void HandlerUnsubscribesItself_CompletesCurrentInvocation()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocations = 0;

			ISubscriptionSingleArg<int> subscription = null;

			subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					invocations++;

					subscription.Unsubscribe();
				});

			subscription.Subscribe(broadcaster);

			broadcaster.Publish(1);

			Assert.AreEqual(1, invocations);
			Assert.IsFalse(subscription.Active);
			Assert.AreEqual(0, broadcaster.SubscriptionCount);

			broadcaster.Publish(2);

			Assert.AreEqual(1, invocations);
		}

		[Test]
		public void HandlerSubscribesNewHandler_InvokedFromNextPassOnly()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationsA = 0;
			int invocationsC = 0;

			ISubscriptionSingleArg<int> subscriptionC = null;

			subscriptionC = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationsC++);

			var subscriptionA = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					invocationsA++;

					if (!subscriptionC.Active)
					{
						subscriptionC.Subscribe(broadcaster);
					}
				});

			subscriptionA.Subscribe(broadcaster);

			// C is added to the bag but is not part of the current snapshot.
			broadcaster.Publish(1);

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(0, invocationsC);

			// From the next publish on, C is invoked.
			broadcaster.Publish(2);

			Assert.AreEqual(2, invocationsA);
			Assert.AreEqual(1, invocationsC);
		}

		[Test]
		public void HandlerCallsUnsubscribeAll_RemainingHandlersSkipped()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationsA = 0;
			int invocationsB = 0;
			int invocationsC = 0;

			var subscriptionA = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					invocationsA++;

					broadcaster.UnsubscribeAll();
				});

			var subscriptionB = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationsB++);

			var subscriptionC = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationsC++);

			subscriptionA.Subscribe(broadcaster);
			subscriptionB.Subscribe(broadcaster);
			subscriptionC.Subscribe(broadcaster);

			broadcaster.Publish(1);

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(0, invocationsB);
			Assert.AreEqual(0, invocationsC);
			Assert.AreEqual(0, broadcaster.SubscriptionCount);

			broadcaster.Publish(2);

			Assert.AreEqual(1, invocationsA);
			Assert.AreEqual(0, invocationsB);
			Assert.AreEqual(0, invocationsC);
		}

		[Test]
		public void HandlerTriggersNestedPublish_BothPassesComplete()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationsA = 0;
			int invocationsB = 0;

			bool nested = false;

			var subscriptionA = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					invocationsA++;

					if (!nested)
					{
						nested = true;

						// Nested publish takes its own snapshot from the pool.
						broadcaster.Publish(value + 10);
					}
				});

			var subscriptionB = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationsB++);

			subscriptionA.Subscribe(broadcaster);
			subscriptionB.Subscribe(broadcaster);

			broadcaster.Publish(1);

			// Outer pass: A(1) -> nested pass A(11), B(11) -> outer resumes B(1).
			Assert.AreEqual(2, invocationsA);
			Assert.AreEqual(2, invocationsB);
			Assert.AreEqual(2, broadcaster.SubscriptionCount);
			Assert.IsTrue(subscriptionA.Active);
			Assert.IsTrue(subscriptionB.Active);
		}
	}
}
