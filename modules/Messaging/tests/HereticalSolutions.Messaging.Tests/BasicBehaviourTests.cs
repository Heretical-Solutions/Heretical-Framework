using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Delegates.Factories;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section B: basic register/subscribe/send/unsubscribe
	/// behaviour (B1–B9).
	/// </summary>
	public class BasicBehaviourTests
	{
		private IMessageBus bus;

		[SetUp]
		public void SetUp()
		{
			bus = BusFixture.CreateBus();
		}

		[Test]
		public void B1_SendConvenience_HandlerReceivesWrittenPayload()
		{
			bus.RegisterMessageType<TestMessage>();

			TestMessage received = null;

			bus.Subscribe<TestMessage>(
				message => received = message);

			bus.Send<TestMessage>(
				message =>
				{
					message.Value = 42;
					message.Text = "hello";
				});

			Assert.NotNull(received);
			Assert.AreEqual(42, received.Value);
			Assert.AreEqual("hello", received.Text);
		}

		[Test]
		public void B2_TwoSubscribers_InvokedInSubscriptionOrder()
		{
			bus.RegisterMessageType<TestMessage>();

			var invocationOrder = new List<int>();

			bus.Subscribe<TestMessage>(
				message => invocationOrder.Add(1));

			bus.Subscribe<TestMessage>(
				message => invocationOrder.Add(2));

			bus.Send<TestMessage>(
				message => { });

			CollectionAssert.AreEqual(
				new[] { 1, 2 },
				invocationOrder);
		}

		[Test]
		public void B3_TwoMessageTypes_NoCrossDelivery()
		{
			bus.RegisterMessageType<TestMessage>();
			bus.RegisterMessageType<OtherMessage>();

			int testInvocations = 0;
			int otherInvocations = 0;

			bus.Subscribe<TestMessage>(
				message => testInvocations++);

			bus.Subscribe<OtherMessage>(
				message => otherInvocations++);

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, testInvocations);
			Assert.AreEqual(0, otherInvocations);
		}

		[Test]
		public void B4_Unsubscribe_StopsDelivery_BothWays()
		{
			bus.RegisterMessageType<TestMessage>();

			int invocations = 0;

			var subscription = bus.Subscribe<TestMessage>(
				message => invocations++);

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, invocations);

			// Delegates-native unsubscribe.
			Assert.IsTrue(subscription.Unsubscribe());

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, invocations);

			// Bus-side unsubscribe overload.
			var subscription2 = bus.Subscribe<TestMessage>(
				message => invocations++);

			Assert.IsTrue(
				bus.Unsubscribe<TestMessage>(
					subscription2));

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, invocations);
		}

		[Test]
		public void B5_ExplicitSubscription_Attaches_DoubleAttachReturnsFalse()
		{
			bus.RegisterMessageType<TestMessage>();

			var subscriptionFactory = new SubscriptionFactory(
				null);

			int invocations = 0;

			var subscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TestMessage>(
						message => invocations++);

			Assert.IsTrue(
				bus.Subscribe<TestMessage>(
					subscription));

			Assert.IsTrue(subscription.Active);

			// Double-attach of an already-active subscription: false, not throw.
			Assert.IsFalse(
				bus.Subscribe<TestMessage>(
					subscription));

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, invocations);
		}

		[Test]
		public void B6_PopOrSendOfUnregisteredType_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => bus.Pop<OtherMessage>());

			Assert.Throws<ArgumentException>(
				() => bus.Send<OtherMessage>(
					message => { }));

			Assert.Throws<ArgumentException>(
				() => bus.Subscribe<OtherMessage>(
					message => { }));
		}

		[Test]
		public void B7_BusCleanup_DetachesSubscriptions()
		{
			bus.RegisterMessageType<TestMessage>();

			var subscription = bus.Subscribe<TestMessage>(
				message => { });

			Assert.IsTrue(subscription.Active);

			bus.Cleanup();

			Assert.IsFalse(subscription.Active);
		}

		[Test]
		public void B8_RegistrationLifecycle_IsRegisteredAndUnregister()
		{
			Assert.IsFalse(bus.IsRegistered<TestMessage>());

			bus.RegisterMessageType<TestMessage>();

			Assert.IsTrue(bus.IsRegistered<TestMessage>());

			Assert.IsTrue(bus.UnregisterMessageType<TestMessage>());

			Assert.IsFalse(bus.IsRegistered<TestMessage>());

			Assert.IsFalse(bus.UnregisterMessageType<TestMessage>());
		}

		[Test]
		public void B9_ResetDelegate_AppliedOnEveryPop()
		{
			bus.RegisterMessageType<TestMessage>(
				default,
				message => message.Value = -1);

			// Dirty the instance and recycle it.
			bus.Send<TestMessage>(
				message => message.Value = 5);

			// The next pop must see the reset value, not the dirty one.
			var lease = bus.Pop<TestMessage>();

			Assert.AreEqual(-1, lease.Message.Value);

			bus.Send(lease);
		}
	}
}
