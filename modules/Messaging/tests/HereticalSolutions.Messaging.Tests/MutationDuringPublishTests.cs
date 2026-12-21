using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Delegates;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Mutation-during-publish semantics through the bus API, pinning the
	/// Delegates snapshot table (unsubscribe-ahead → skipped; subscribe
	/// during publish → not in this pass).
	/// </summary>
	public class MutationDuringPublishTests
	{
		private IMessageBus bus;

		[SetUp]
		public void SetUp()
		{
			bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();
		}

		[Test]
		public void UnsubscribeNotYetInvokedHandler_SkippedThisPass()
		{
			var invoked = new List<string>();

			ISubscriptionSingleArg<TestMessage> subscriptionB = null;

			var subscriptionA = bus.Subscribe<TestMessage>(
				message =>
				{
					invoked.Add("A");

					subscriptionB.Unsubscribe();
				});

			subscriptionB = bus.Subscribe<TestMessage>(
				message => invoked.Add("B"));

			bus.Send<TestMessage>(
				message => { });

			CollectionAssert.AreEqual(
				new[] { "A" },
				invoked);

			// From the next publish, B is absent entirely.
			bus.Send<TestMessage>(
				message => { });

			CollectionAssert.AreEqual(
				new[] { "A", "A" },
				invoked);
		}

		[Test]
		public void SubscribeDuringPublish_NotInvokedThisPass_InvokedNextPass()
		{
			var invoked = new List<string>();

			bus.Subscribe<TestMessage>(
				message =>
				{
					invoked.Add("A");

					if (invoked.Count == 1)
					{
						bus.Subscribe<TestMessage>(
							nested => invoked.Add("B"));
					}
				});

			bus.Send<TestMessage>(
				message => { });

			CollectionAssert.AreEqual(
				new[] { "A" },
				invoked);

			bus.Send<TestMessage>(
				message => { });

			CollectionAssert.AreEqual(
				new[] { "A", "A", "B" },
				invoked);
		}

		[Test]
		public void UnsubscribeAllDuringPublish_RemainingHandlersSkipped()
		{
			var invoked = new List<string>();

			ISubscriptionSingleArg<TestMessage> subscriptionB = null;
			ISubscriptionSingleArg<TestMessage> subscriptionC = null;

			var subscriptionA = bus.Subscribe<TestMessage>(
				message =>
				{
					invoked.Add("A");

					subscriptionB.Unsubscribe();
					subscriptionC.Unsubscribe();
				});

			subscriptionB = bus.Subscribe<TestMessage>(
				message => invoked.Add("B"));

			subscriptionC = bus.Subscribe<TestMessage>(
				message => invoked.Add("C"));

			bus.Send<TestMessage>(
				message => { });

			CollectionAssert.AreEqual(
				new[] { "A" },
				invoked);
		}
	}
}
