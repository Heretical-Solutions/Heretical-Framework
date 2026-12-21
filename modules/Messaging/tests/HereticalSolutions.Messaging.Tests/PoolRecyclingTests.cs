using NUnit.Framework;

using HereticalSolutions.Allocations;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section P: message pool recycling (P1–P3).
	/// </summary>
	public class PoolRecyclingTests
	{
		private IMessageBus bus;

		[SetUp]
		public void SetUp()
		{
			bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();
		}

		[Test]
		public void P1_AfterSend_LaterPop_ReusesTheInstance()
		{
			TestMessage seenInstance = null;

			bus.Subscribe<TestMessage>(
				message => seenInstance = message);

			bus.Send<TestMessage>(
				message => { });

			Assert.NotNull(seenInstance);

			var lease = bus.Pop<TestMessage>();

			Assert.AreSame(seenInstance, lease.Message);

			bus.Send(lease);
		}

		[Test]
		public void P2_PoolGrowth_RespectsConfiguration()
		{
			bus.RegisterMessageType<OtherMessage>(
				new MessagePoolConfiguration
				{
					InitialAllocation =
						new AllocationDescriptor
						{
							Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
							Amount = 2,
						},

					AdditionalAllocation =
						new AllocationDescriptor
						{
							Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
							Amount = 3,
						},
				});

			// Two initial instances...
			var leaseA = bus.Pop<OtherMessage>();
			var leaseB = bus.Pop<OtherMessage>();

			Assert.AreNotSame(leaseA.Message, leaseB.Message);

			// ...both checked out: the third pop must come from a growth
			// batch (distinct again, not a recycled initial).
			var leaseC = bus.Pop<OtherMessage>();

			Assert.AreNotSame(leaseA.Message, leaseC.Message);
			Assert.AreNotSame(leaseB.Message, leaseC.Message);

			bus.Send(leaseA);
			bus.Send(leaseB);
			bus.Send(leaseC);
		}

		[Test]
		public void P3_PostedButUndeliveredMessage_IsNotRecycledEarly()
		{
			var leaseA = bus.Pop<TestMessage>();

			bus.Post(leaseA);

			// leaseA's instance is parked in the mailbox — the next pop must
			// be a different instance.
			var leaseB = bus.Pop<TestMessage>();

			Assert.AreNotSame(leaseA.Message, leaseB.Message);

			bus.DeliverMailbox();

			bus.Send(leaseB);
		}
	}
}
