using System;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for attaching a handler to a broadcaster through the erased
	/// <see cref="ISubscribable"/> handle and detaching it through the
	/// returned <see cref="ISubscription"/>.
	/// </summary>
	[TestFixture]
	public class NonAllocSubscribableBridgeTests
	{
		private static IBroadcasterSingleArg<T> Broadcaster<T>()
		{
			return new PublisherFactory(
				new PoolCoreFactory(),
				new NonAllocBagFactory(),
				null).BuildBroadcasterSingleArg<T>();
		}

		[Test]
		public void Subscribe_WithAction_ReceivesNotification()
		{
			ISubscribable broadcaster = Broadcaster<string>();

			string received = null;

			broadcaster.Subscribe<string>(value => received = value);

			((IBroadcasterSingleArg<string>)broadcaster).Publish("hello");

			Assert.AreEqual("hello", received);
		}

		[Test]
		public void Subscribe_WithAction_ReturnsSubscriptionHandle()
		{
			ISubscribable broadcaster = Broadcaster<string>();

			var subscription = broadcaster.Subscribe<string>(_ => { });

			Assert.IsNotNull(subscription);
			Assert.IsTrue(subscription.Active);
		}

		[Test]
		public void Unsubscribe_WithHandle_StopsNotifications()
		{
			ISubscribable broadcaster = Broadcaster<string>();

			int callCount = 0;

			var subscription = broadcaster.Subscribe<string>(_ => callCount++);

			((IBroadcasterSingleArg<string>)broadcaster).Publish("first");
			Assert.AreEqual(1, callCount);

			subscription.Unsubscribe();

			((IBroadcasterSingleArg<string>)broadcaster).Publish("second");
			Assert.AreEqual(1, callCount);
		}

		[Test]
		public void UnsubscribeAll_RemovesAllHandlers()
		{
			ISubscribable broadcaster = Broadcaster<string>();

			int count1 = 0;
			int count2 = 0;

			broadcaster.Subscribe<string>(_ => count1++);
			broadcaster.Subscribe<string>(_ => count2++);

			((IBroadcasterSingleArg<string>)broadcaster).Publish("test");
			Assert.AreEqual(1, count1);
			Assert.AreEqual(1, count2);

			broadcaster.UnsubscribeAll();

			((IBroadcasterSingleArg<string>)broadcaster).Publish("test2");
			Assert.AreEqual(1, count1);
			Assert.AreEqual(1, count2);
		}

		[Test]
		public void Subscribe_MultiArgs_ReceivesNotification()
		{
			var broadcaster = Broadcaster<object[]>();

			object[] receivedArgs = null;

			broadcaster.Subscribe<object[]>(args => receivedArgs = args);

			var payload = new object[] { "stateA", "stateB" };

			broadcaster.Publish(payload);

			Assert.AreSame(payload, receivedArgs);
		}
	}
}
