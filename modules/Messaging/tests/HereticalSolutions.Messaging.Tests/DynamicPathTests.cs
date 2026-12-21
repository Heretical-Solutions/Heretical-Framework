using System;

using NUnit.Framework;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section D: dynamic (<see cref="Type"/>-based) paths (D1–D3) —
	/// convenience for tooling/serialization, allocating by contract.
	/// </summary>
	public class DynamicPathTests
	{
		private IMessageBus bus;

		[SetUp]
		public void SetUp()
		{
			bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();
		}

		[Test]
		public void D1_UntypedPopAndSend_DeliversToGenericSubscribers()
		{
			TestMessage received = null;

			bus.Subscribe<TestMessage>(
				message => received = message);

			var lease = bus.Pop(
				typeof(TestMessage));

			Assert.IsInstanceOf<TestMessage>(lease.Message);

			((TestMessage)lease.Message).Value = 7;

			bus.Send(lease);

			Assert.NotNull(received);
			Assert.AreEqual(7, received.Value);
		}

		[Test]
		public void D2_DynamicSubscribe_ReceivesMessages_UnsubscribeWorks()
		{
			int invocations = 0;

			Action<TestMessage> handler =
				message => invocations++;

			var subscription = bus.Subscribe(
				typeof(TestMessage),
				handler);

			Assert.NotNull(subscription);
			Assert.IsTrue(subscription.Active);

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, invocations);

			Assert.IsTrue(subscription.Unsubscribe());

			bus.Send<TestMessage>(
				message => { });

			Assert.AreEqual(1, invocations);
		}

		[Test]
		public void D3_DynamicSubscribe_WrongSignatureOrUnregistered_Rejected()
		{
			// Wrong delegate signature for the registered type.
			Action<OtherMessage> wrongHandler =
				message => { };

			var rejected = bus.Subscribe(
				typeof(TestMessage),
				wrongHandler);

			Assert.IsNull(rejected);

			// Unregistered type, even with the matching signature.
			var unregistered = bus.Subscribe(
				typeof(OtherMessage),
				wrongHandler);

			Assert.IsNull(unregistered);
		}
	}
}
