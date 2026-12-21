using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Matrix section C: concurrency (C1–C4). Timeout-guarded — a deadlock
	/// shows up as a timeout failure, not a hung runner.
	/// </summary>
	public class ConcurrentTests
	{
		private const int PRODUCER_COUNT = 4;

		private const int MESSAGES_PER_PRODUCER = 250;

		private const int TIMEOUT_MS = 30000;

		[Test]
		public void C1_HammerPost_FromManyThreads_DeliversExactlyOnceEach()
		{
			var bus = BusFixture.CreateConcurrentBus();

			bus.RegisterMessageType<TestMessage>();

			var delivered = new ConcurrentBag<int>();

			bus.Subscribe<TestMessage>(
				message => delivered.Add(message.Value));

			int sequence = 0;

			Task[] producers = new Task[PRODUCER_COUNT];

			for (int p = 0; p < PRODUCER_COUNT; p++)
			{
				producers[p] = Task.Run(
					() =>
					{
						for (int j = 0; j < MESSAGES_PER_PRODUCER; j++)
						{
							int value =
								Interlocked.Increment(
									ref sequence);

							bus.Post<TestMessage>(
								message => message.Value = value);
						}
					});
			}

			Assert.IsTrue(
				Task.WaitAll(producers, TIMEOUT_MS),
				"Producers deadlocked");

			int expectedTotal = PRODUCER_COUNT * MESSAGES_PER_PRODUCER;

			Assert.AreEqual(expectedTotal, bus.PendingCount);

			int deliveredCount = bus.DeliverMailbox();

			Assert.AreEqual(expectedTotal, deliveredCount);
			Assert.AreEqual(expectedTotal, delivered.Count);

			// No loss, no duplication.
			Assert.AreEqual(
				expectedTotal,
				new System.Collections.Generic.HashSet<int>(delivered).Count);
		}

		[Test]
		public void C2_ConcurrentSend_WithSubscriptionChurn_NoDeadlock()
		{
			var bus = BusFixture.CreateConcurrentBus();

			bus.RegisterMessageType<TestMessage>();

			long receivedTotal = 0;

			bus.Subscribe<TestMessage>(
				message => Interlocked.Increment(ref receivedTotal));

			var stopSignal = new ManualResetEventSlim(false);

			var tasks = new System.Collections.Generic.List<Task>();

			for (int p = 0; p < PRODUCER_COUNT; p++)
			{
				tasks.Add(
					Task.Run(
						() =>
						{
							while (!stopSignal.IsSet)
							{
								bus.Send<TestMessage>(
									message => { });
							}
						}));
			}

			// Subscription churn on another thread.
			tasks.Add(
				Task.Run(
					() =>
					{
						for (int i = 0; i < 200; i++)
						{
							var subscription =
								bus.Subscribe<TestMessage>(
									message => { });

							subscription.Unsubscribe();
						}
					}));

			Thread.Sleep(250);

			stopSignal.Set();

			Assert.IsTrue(
				Task.WaitAll(tasks.ToArray(), TIMEOUT_MS),
				"Deadlock under concurrent send + churn");

			Assert.Greater(
				Interlocked.Read(ref receivedTotal),
				0,
				"No deliveries happened at all");
		}

		[Test]
		public void C3_CrossThreadPost_MainThreadDelivers_PayloadsIntact()
		{
			var bus = BusFixture.CreateConcurrentBus();

			bus.RegisterMessageType<TestMessage>();

			var delivered = new ConcurrentBag<string>();

			bus.Subscribe<TestMessage>(
				message => delivered.Add(message.Text));

			int expectedTotal = PRODUCER_COUNT * MESSAGES_PER_PRODUCER;

			var producer = Task.Run(
				() =>
				{
					for (int i = 0; i < expectedTotal; i++)
					{
						string payload = $"payload-{i}";

						bus.Post<TestMessage>(
							message => message.Text = payload);
					}
				});

			Assert.IsTrue(
				producer.Wait(TIMEOUT_MS),
				"Producer deadlocked");

			bus.DeliverMailbox();

			Assert.AreEqual(expectedTotal, delivered.Count);

			foreach (var payload in delivered)
			{
				Assert.IsTrue(
					payload.StartsWith("payload-"),
					$"Corrupted payload: {payload}");
			}
		}

		[Test]
		public void C4_RegistrationFromWorker_WhileMainPumps()
		{
			var bus = BusFixture.CreateConcurrentBus();

			bus.RegisterMessageType<TestMessage>();

			int testDelivered = 0;
			int otherDelivered = 0;

			bus.Subscribe<TestMessage>(
				message => Interlocked.Increment(ref testDelivered));

			// Worker: register a new type mid-traffic, subscribe and post.
			var worker = Task.Run(
				() =>
				{
					Thread.Sleep(50);

					bus.RegisterMessageType<OtherMessage>();

					bus.Subscribe<OtherMessage>(
						message => Interlocked.Increment(ref otherDelivered));

					for (int i = 0; i < 100; i++)
					{
						bus.Post<OtherMessage>(
							message => { });
					}
				});

			// Main: continuous traffic + pumping.
			while (!worker.IsCompleted)
			{
				bus.Post<TestMessage>(
					message => { });

				bus.DeliverMailbox();
			}

			Assert.IsTrue(
				worker.Wait(TIMEOUT_MS));

			bus.DeliverMailbox();

			Assert.Greater(testDelivered, 0);
			Assert.AreEqual(100, otherDelivered);
		}
	}
}
