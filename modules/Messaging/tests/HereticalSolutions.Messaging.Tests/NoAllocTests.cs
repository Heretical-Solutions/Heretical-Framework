using System;

using NUnit.Framework;

using HereticalSolutions.Delegates.Concurrent.Factories;
using HereticalSolutions.Delegates.Factories;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section N: no-alloc verification of the hot paths via
	/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> (N1–N3; N3 covers
	/// the concurrent bus).
	/// Mirrors the Delegates module's NoAllocTests methodology: warm up first
	/// (pool growth, first snapshot-context pops, queue growth), then
	/// measure.
	/// </summary>
	public class NoAllocTests
	{
		private static int staticInvocations;

		private static void StaticHandler(
			TestMessage message)
		{
			staticInvocations++;
		}

		private const int WARMUP_ITERATIONS = 100;

		private const int MEASURED_ITERATIONS = 1000;

		[Test]
		public void N1_SendLoop_AfterWarmup_AllocatesZeroBytes()
		{
			var bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();

			// Explicit subscription, static handler — no closures anywhere.
			var subscriptionFactory = new SubscriptionFactory(
				null);

			var subscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TestMessage>(
						StaticHandler);

			bus.Subscribe<TestMessage>(
				subscription);

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				var warmLease = bus.Pop<TestMessage>();

				warmLease.Message.Value = i;

				bus.Send(warmLease);
			}

			long allocatedBefore =
				GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				var lease = bus.Pop<TestMessage>();

				lease.Message.Value = i;

				bus.Send(lease);
			}

			long allocated =
				GC.GetAllocatedBytesForCurrentThread()
				- allocatedBefore;

			Assert.AreEqual(
				0,
				allocated,
				"Pop/write/Send loop must not allocate after warm-up");
		}

		[Test]
		public void N2_PostAndDeliverLoop_AfterWarmup_AllocatesZeroBytes()
		{
			var bus = BusFixture.CreateBus();

			bus.RegisterMessageType<TestMessage>();

			var subscriptionFactory = new SubscriptionFactory(
				null);

			var subscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TestMessage>(
						StaticHandler);

			bus.Subscribe<TestMessage>(
				subscription);

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				var warmLease = bus.Pop<TestMessage>();

				warmLease.Message.Value = i;

				bus.Post(warmLease);

				bus.DeliverMailbox();
			}

			long allocatedBefore =
				GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				var lease = bus.Pop<TestMessage>();

				lease.Message.Value = i;

				bus.Post(lease);

				bus.DeliverMailbox();
			}

			long allocated =
				GC.GetAllocatedBytesForCurrentThread()
				- allocatedBefore;

			Assert.AreEqual(
				0,
				allocated,
				"Pop/write/Post/DeliverMailbox loop must not allocate after warm-up");
		}

		[Test]
		public void N3_ConcurrentBus_SendLoop_AfterWarmup_AllocatesZeroBytes()
		{
			var bus = BusFixture.CreateConcurrentBus();

			bus.RegisterMessageType<TestMessage>();

			var subscriptionFactory = new ConcurrentSubscriptionFactory(
				null);

			var subscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TestMessage>(
						StaticHandler);

			bus.Subscribe<TestMessage>(
				subscription);

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				var warmLease = bus.Pop<TestMessage>();

				warmLease.Message.Value = i;

				bus.Send(warmLease);
			}

			long allocatedBefore =
				GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				var lease = bus.Pop<TestMessage>();

				lease.Message.Value = i;

				bus.Send(lease);
			}

			long allocated =
				GC.GetAllocatedBytesForCurrentThread()
				- allocatedBefore;

			Assert.AreEqual(
				0,
				allocated,
				"Concurrent bus Pop/write/Send loop must not allocate after warm-up (single-threaded)");
		}
	}
}
