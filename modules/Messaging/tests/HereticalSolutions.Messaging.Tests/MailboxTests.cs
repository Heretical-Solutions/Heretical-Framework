using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section M: mailbox semantics (M1–M6), incl. the snapshot
	/// delivery rules from the root plan D7.
	/// </summary>
	public class MailboxTests
	{
		private IMessageBus bus;

		[SetUp]
		public void SetUp()
		{
			bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();
			bus.RegisterMessageType<OtherMessage>();
		}

		[Test]
		public void M1_Post_DoesNotDeliverUntilPump()
		{
			int invocations = 0;

			bus.Subscribe<TestMessage>(
				message => invocations++);

			bus.Post<TestMessage>(
				message => { });

			Assert.AreEqual(0, invocations);

			bus.DeliverMailbox();

			Assert.AreEqual(1, invocations);
		}

		[Test]
		public void M2_FifoOrder_AcrossMixedTypes()
		{
			var delivered = new List<string>();

			bus.Subscribe<TestMessage>(
				message => delivered.Add(
					$"test:{message.Value}"));

			bus.Subscribe<OtherMessage>(
				message => delivered.Add(
					$"other:{message.Value}"));

			bus.Post<TestMessage>(
				message => message.Value = 1);

			bus.Post<OtherMessage>(
				message => message.Value = 2);

			bus.Post<TestMessage>(
				message => message.Value = 3);

			bus.DeliverMailbox();

			CollectionAssert.AreEqual(
				new[] { "test:1", "other:2", "test:3" },
				delivered);
		}

		[Test]
		public void M3_PendingCountAndDeliveredCount_TrackTheQueue()
		{
			Assert.AreEqual(0, bus.PendingCount);

			bus.Post<TestMessage>(
				message => { });

			Assert.AreEqual(1, bus.PendingCount);

			int delivered = bus.DeliverMailbox();

			Assert.AreEqual(1, delivered);
			Assert.AreEqual(0, bus.PendingCount);
		}

		[Test]
		public void M4_PostDuringDelivery_DeferredToNextPump()
		{
			var delivered = new List<int>();

			bus.Subscribe<TestMessage>(
				message =>
				{
					delivered.Add(message.Value);

					if (message.Value == 1)
					{
						bus.Post<TestMessage>(
							nested => nested.Value = 2);
					}
				});

			bus.Post<TestMessage>(
				message => message.Value = 1);

			// The nested post is NOT in the current snapshot.
			bus.DeliverMailbox();

			CollectionAssert.AreEqual(
				new[] { 1 },
				delivered);

			bus.DeliverMailbox();

			CollectionAssert.AreEqual(
				new[] { 1, 2 },
				delivered);
		}

		[Test]
		public void M5_ReentrantDeliver_FromHandler_DrainsOwnSnapshot_WithoutCorruptingOuter()
		{
			var delivered = new List<int>();

			bus.Subscribe<TestMessage>(
				message =>
				{
					delivered.Add(message.Value);

					if (message.Value == 1)
					{
						// Re-entrant pump: drains whatever is queued now
						// (message 2). The outer loop then finds the queue
						// empty and stops instead of dequeuing past it.
						bus.DeliverMailbox();
					}
				});

			bus.Post<TestMessage>(
				message => message.Value = 1);

			bus.Post<TestMessage>(
				message => message.Value = 2);

			Assert.DoesNotThrow(
				() => bus.DeliverMailbox());

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				delivered);

			Assert.AreEqual(0, bus.PendingCount);
		}

		[Test]
		public void M6_Cleanup_WithPendingMailbox_RecyclesQueuedFacades()
		{
			// Re-register OtherMessage with a pool of exactly one instance
			// (SetUp registered it with defaults).
			bus.UnregisterMessageType<OtherMessage>();

			bus.RegisterMessageType<OtherMessage>(
				new MessagePoolConfiguration
				{
					InitialAllocation =
						new AllocationDescriptor
						{
							Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
							Amount = 1,
						},

					AdditionalAllocation =
						new AllocationDescriptor
						{
							Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
							Amount = 1,
						},
				});

			object firstInstance;

			var lease = bus.Pop<OtherMessage>();

			firstInstance = lease.Message;

			bus.Post(lease);

			bus.Cleanup();

			// The queued facade must have been recycled: the next pop of the
			// one-element pool returns the same instance.
			var lease2 = bus.Pop<OtherMessage>();

			Assert.AreSame(firstInstance, lease2.Message);

			bus.Send(lease2);
		}
	}
}
