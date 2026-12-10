using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Delegates.Tests
{
	/// <summary>
	/// Matrix section 1: basic subscribe/publish/unsubscribe behaviour for
	/// all arities (0..3). The deep lifecycle matrix (1.5-1.11) is exercised
	/// at arities 0 and 1; arities 2 and 3 share the same base classes and
	/// publisher code path, so they are covered by the arg-verbatim and
	/// subscribe/unsubscribe tests.
	/// </summary>
	public class BasicBehaviourTests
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

		#region Arity 0 (pinger)

		[Test]
		public void Pinger_SubscribeThenPublish_HandlerInvokedOnce()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			Assert.IsTrue(subscription.Subscribe(pinger));
			Assert.IsTrue(subscription.Active);
			Assert.AreEqual(1, pinger.SubscriptionCount);

			pinger.Publish();

			Assert.AreEqual(1, invocationCount);
		}

		[Test]
		public void Pinger_PublishWithZeroSubscribers_NoOp()
		{
			var pinger = publisherFactory.BuildPinger();

			Assert.DoesNotThrow(() => pinger.Publish());

			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		[Test]
		public void Pinger_TwoSubscribers_InvokedInSubscriptionOrder()
		{
			var pinger = publisherFactory.BuildPinger();

			var invocationOrder = new List<int>();

			var subscriptionA = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationOrder.Add(1));

			var subscriptionB = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationOrder.Add(2));

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			pinger.Publish();

			Assert.AreEqual(new[] { 1, 2 }, invocationOrder.ToArray());
		}

		[Test]
		public void Pinger_UnsubscribeThenPublish_HandlerNotInvoked()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			subscription.Subscribe(pinger);

			Assert.IsTrue(subscription.Unsubscribe());
			Assert.IsFalse(subscription.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);

			pinger.Publish();

			Assert.AreEqual(0, invocationCount);
		}

		[Test]
		public void Pinger_UnsubscribeInactiveSubscription_ReturnsFalse()
		{
			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			Assert.IsFalse(subscription.Unsubscribe());
		}

		[Test]
		public void Pinger_DoubleSubscribe_ReturnsFalseAndInvokesOnce()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			Assert.IsTrue(subscription.Subscribe(pinger));
			Assert.IsFalse(subscription.Subscribe(pinger));
			Assert.AreEqual(1, pinger.SubscriptionCount);

			pinger.Publish();

			Assert.AreEqual(1, invocationCount);
		}

		[Test]
		public void Pinger_SubscribeToSecondPublisherWhileActive_ReturnsFalse()
		{
			var pingerA = publisherFactory.BuildPinger();
			var pingerB = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			Assert.IsTrue(subscription.Subscribe(pingerA));
			Assert.IsFalse(subscription.Subscribe(pingerB));

			pingerB.Publish();

			Assert.AreEqual(0, invocationCount);

			pingerA.Publish();

			Assert.AreEqual(1, invocationCount);
		}

		[Test]
		public void Pinger_UnsubscribeThenResubscribe_WorksAgain()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			subscription.Subscribe(pinger);
			subscription.Unsubscribe();

			Assert.IsTrue(subscription.Subscribe(pinger));

			pinger.Publish();

			Assert.AreEqual(1, invocationCount);
		}

		[Test]
		public void Pinger_UnsubscribeAll_DeactivatesAllSubscriptions()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscriptionA = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			var subscriptionB = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			pinger.UnsubscribeAll();

			Assert.IsFalse(subscriptionA.Active);
			Assert.IsFalse(subscriptionB.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);

			pinger.Publish();

			Assert.AreEqual(0, invocationCount);
		}

		[Test]
		public void Pinger_AllSubscriptions_EnumeratesActiveSet()
		{
			var pinger = publisherFactory.BuildPinger();

			var subscriptionA = subscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			var subscriptionB = subscriptionFactory.BuildSubscriptionNoArgs(
				() => { });

			subscriptionA.Subscribe(pinger);
			subscriptionB.Subscribe(pinger);

			var enumerated = new List<ISubscriptionNoArgs>();

			foreach (var subscription in pinger.AllSubscriptions)
			{
				enumerated.Add(subscription);
			}

			Assert.AreEqual(2, enumerated.Count);
			Assert.Contains(subscriptionA, enumerated);
			Assert.Contains(subscriptionB, enumerated);
		}

		[Test]
		public void Pinger_Cleanup_DeactivatesSubscriptions()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			subscription.Subscribe(pinger);

			pinger.Cleanup();

			Assert.IsFalse(subscription.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);

			pinger.Publish();

			Assert.AreEqual(0, invocationCount);
		}

		[Test]
		public void Pinger_Dispose_DeactivatesSubscriptions()
		{
			var pinger = publisherFactory.BuildPinger();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionNoArgs(
				() => invocationCount++);

			subscription.Subscribe(pinger);

			pinger.Dispose();

			Assert.IsFalse(subscription.Active);
			Assert.AreEqual(0, pinger.SubscriptionCount);
		}

		#endregion

		#region Arity 1 (broadcaster single arg)

		[Test]
		public void BroadcasterSingleArg_SubscribeThenPublish_ArgumentReceivedVerbatim()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationCount = 0;
			int received = 0;

			var subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value =>
				{
					invocationCount++;
					received = value;
				});

			Assert.IsTrue(subscription.Subscribe(broadcaster));

			broadcaster.Publish(42);

			Assert.AreEqual(1, invocationCount);
			Assert.AreEqual(42, received);
		}

		[Test]
		public void BroadcasterSingleArg_ReferenceArgument_IdentityPreserved()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<object>();

			object payload = new object();
			object received = null;

			var subscription = subscriptionFactory.BuildSubscriptionSingleArg<object>(
				value => received = value);

			subscription.Subscribe(broadcaster);

			broadcaster.Publish(payload);

			Assert.AreSame(payload, received);
		}

		[Test]
		public void BroadcasterSingleArg_UnsubscribeThenPublish_HandlerNotInvoked()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationCount++);

			subscription.Subscribe(broadcaster);
			subscription.Unsubscribe();

			broadcaster.Publish(1);

			Assert.AreEqual(0, invocationCount);
			Assert.AreEqual(0, broadcaster.SubscriptionCount);
		}

		[Test]
		public void BroadcasterSingleArg_DoubleSubscribe_ReturnsFalseAndInvokesOnce()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationCount++);

			Assert.IsTrue(subscription.Subscribe(broadcaster));
			Assert.IsFalse(subscription.Subscribe(broadcaster));

			broadcaster.Publish(1);

			Assert.AreEqual(1, invocationCount);
		}

		[Test]
		public void BroadcasterSingleArg_UnsubscribeAll_DeactivatesAll()
		{
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			var subscriptionA = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => { });

			var subscriptionB = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => { });

			subscriptionA.Subscribe(broadcaster);
			subscriptionB.Subscribe(broadcaster);

			broadcaster.UnsubscribeAll();

			Assert.IsFalse(subscriptionA.Active);
			Assert.IsFalse(subscriptionB.Active);
			Assert.AreEqual(0, broadcaster.SubscriptionCount);
		}

		[Test]
		public void BroadcasterSingleArg_PublisherView_CannotUnsubscribe()
		{
			// Compile-time guarantee: the IPublisherSingleArg view exposes no
			// subscribe API. This test documents the intended usage split.
			var broadcaster = publisherFactory.BuildBroadcasterSingleArg<int>();

			IPublisherSingleArg<int> publisherView = broadcaster;

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionSingleArg<int>(
				value => invocationCount++);

			subscription.Subscribe(broadcaster);

			publisherView.Publish(7);

			Assert.AreEqual(1, invocationCount);
		}

		#endregion

		#region Arity 2 (broadcaster two args)

		[Test]
		public void BroadcasterTwoArgs_SubscribeThenPublish_ArgumentsReceivedVerbatim()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, string>();

			int invocationCount = 0;
			int receivedA = 0;
			string receivedB = null;

			var subscription = subscriptionFactory.BuildSubscriptionTwoArgs<int, string>(
				(a, b) =>
				{
					invocationCount++;
					receivedA = a;
					receivedB = b;
				});

			Assert.IsTrue(subscription.Subscribe(broadcaster));

			broadcaster.Publish(7, "seven");

			Assert.AreEqual(1, invocationCount);
			Assert.AreEqual(7, receivedA);
			Assert.AreEqual("seven", receivedB);
		}

		[Test]
		public void BroadcasterTwoArgs_UnsubscribeThenPublish_HandlerNotInvoked()
		{
			var broadcaster = publisherFactory.BuildBroadcasterTwoArgs<int, int>();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionTwoArgs<int, int>(
				(a, b) => invocationCount++);

			subscription.Subscribe(broadcaster);
			subscription.Unsubscribe();

			broadcaster.Publish(1, 2);

			Assert.AreEqual(0, invocationCount);
		}

		#endregion

		#region Arity 3 (broadcaster three args)

		[Test]
		public void BroadcasterThreeArgs_SubscribeThenPublish_ArgumentsReceivedVerbatim()
		{
			var broadcaster = publisherFactory.BuildBroadcasterThreeArgs<int, string, float>();

			int invocationCount = 0;
			int receivedA = 0;
			string receivedB = null;
			float receivedC = 0f;

			var subscription = subscriptionFactory.BuildSubscriptionThreeArgs<int, string, float>(
				(a, b, c) =>
				{
					invocationCount++;
					receivedA = a;
					receivedB = b;
					receivedC = c;
				});

			Assert.IsTrue(subscription.Subscribe(broadcaster));

			broadcaster.Publish(3, "three", 3.5f);

			Assert.AreEqual(1, invocationCount);
			Assert.AreEqual(3, receivedA);
			Assert.AreEqual("three", receivedB);
			Assert.AreEqual(3.5f, receivedC);
		}

		[Test]
		public void BroadcasterThreeArgs_UnsubscribeThenPublish_HandlerNotInvoked()
		{
			var broadcaster = publisherFactory.BuildBroadcasterThreeArgs<int, int, int>();

			int invocationCount = 0;

			var subscription = subscriptionFactory.BuildSubscriptionThreeArgs<int, int, int>(
				(a, b, c) => invocationCount++);

			subscription.Subscribe(broadcaster);
			subscription.Unsubscribe();

			broadcaster.Publish(1, 2, 3);

			Assert.AreEqual(0, invocationCount);
		}

		#endregion
	}
}
