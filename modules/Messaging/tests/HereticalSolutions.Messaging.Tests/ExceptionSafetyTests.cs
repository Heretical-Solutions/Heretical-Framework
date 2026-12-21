using System;

using NUnit.Framework;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section E: exception safety (E1–E3) — messages are recycled
	/// even when handlers/writers throw, and the mailbox preserves
	/// undelivered entries.
	/// </summary>
	public class ExceptionSafetyTests
	{
		private IMessageBus bus;

		[SetUp]
		public void SetUp()
		{
			bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();
		}

		[Test]
		public void E1_HandlerThrowsOnSend_ExceptionPropagates_MessageStillRecycled()
		{
			TestMessage seenInstance = null;

			var throwingSubscription = bus.Subscribe<TestMessage>(
				message =>
				{
					seenInstance = message;

					throw new InvalidOperationException("handler failure");
				});

			Assert.Throws<InvalidOperationException>(
				() => bus.Send<TestMessage>(
					message => { }));

			Assert.NotNull(seenInstance);

			// Remove the throwing handler before recycling via Send.
			throwingSubscription.Unsubscribe();

			// The instance was recycled despite the throw.
			var lease = bus.Pop<TestMessage>();

			Assert.AreSame(seenInstance, lease.Message);

			bus.Send(lease);
		}

		[Test]
		public void E2_WriteDelegateThrowsOnSendConvenience_FacadeStillRecycled_NothingPublished()
		{
			int invocations = 0;

			bus.Subscribe<TestMessage>(
				message => invocations++);

			TestMessage seenInstance = null;

			Assert.Throws<InvalidOperationException>(
				() => bus.Send<TestMessage>(
					message =>
					{
						seenInstance = message;

						throw new InvalidOperationException("write failure");
					}));

			Assert.AreEqual(0, invocations);

			// The facade was recycled despite the throw.
			var lease = bus.Pop<TestMessage>();

			Assert.AreSame(seenInstance, lease.Message);

			bus.Send(lease);
		}

		[Test]
		public void E3_HandlerThrowsOnDeliver_Propagates_RemainingEntriesStayQueued()
		{
			var delivered = new System.Collections.Generic.List<int>();

			var throwingSubscription = bus.Subscribe<TestMessage>(
				message =>
				{
					if (message.Value == 1)
					{
						delivered.Add(message.Value);

						throw new InvalidOperationException("handler failure");
					}

					delivered.Add(message.Value);
				});

			bus.Post<TestMessage>(
				message => message.Value = 1);

			bus.Post<TestMessage>(
				message => message.Value = 2);

			Assert.Throws<InvalidOperationException>(
				() => bus.DeliverMailbox());

			// First message was attempted (and recycled); second is still queued.
			CollectionAssert.AreEqual(
				new[] { 1 },
				delivered);

			Assert.AreEqual(1, bus.PendingCount);

			// Remove the throwing handler; the remaining entry delivers fine.
			throwingSubscription.Unsubscribe();

			bus.Subscribe<TestMessage>(
				message => delivered.Add(message.Value));

			bus.DeliverMailbox();

			CollectionAssert.AreEqual(
				new[] { 1, 2 },
				delivered);

			Assert.AreEqual(0, bus.PendingCount);
		}
	}
}
