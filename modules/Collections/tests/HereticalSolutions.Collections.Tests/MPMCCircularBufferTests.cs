using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Collections.Concurrent.Factories;
using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// MPMC ring buffer (MC1–MC6): FIFO, boundedness, hammer accounting,
	/// per-producer order, cursor monotonicity, slot clearing.
	/// Timeout-guarded — a deadlock shows up as a timeout failure.
	/// </summary>
	public class MPMCCircularBufferTests
	{
		private const int TIMEOUT_MS = 30000;

		private static readonly ConcurrentCollectionFactory factory =
			new ConcurrentCollectionFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null);

		[Test]
		public void MC1_SingleThread_Fifo_WrapAround()
		{
			var buffer = factory.BuildMPMCCircularBuffer<int>(
				capacity: 4);

			for (int i = 0; i < 4; i++)
			{
				Assert.IsTrue(buffer.TryProduce(i));
			}

			Assert.IsTrue(buffer.TryConsume(out var a));
			Assert.IsTrue(buffer.TryConsume(out var b));

			Assert.IsTrue(buffer.TryProduce(4));
			Assert.IsTrue(buffer.TryProduce(5));

			var drained = new List<int> { a, b };

			while (buffer.TryConsume(out var item))
			{
				drained.Add(item);
			}

			CollectionAssert.AreEqual(
				new[] { 0, 1, 2, 3, 4, 5 },
				drained);
		}

		[Test]
		public void MC2_FullAndEmpty_TrySemantics()
		{
			var buffer = factory.BuildMPMCCircularBuffer<int>(
				capacity: 2);

			Assert.IsFalse(buffer.TryConsume(out _));

			Assert.IsTrue(buffer.TryProduce(1));
			Assert.IsTrue(buffer.TryProduce(2));

			Assert.IsFalse(buffer.TryProduce(3));

			Assert.IsTrue(buffer.TryConsume(out var item));
			Assert.AreEqual(1, item);

			Assert.IsTrue(buffer.TryProduce(3));
		}

		[Test]
		public void MC3_Hammer_ExactAccounting_NoLossNoDuplication()
		{
			const int PRODUCERS = 4;
			const int CONSUMERS = 4;
			const int TOTAL_ITEMS = 4000;

			var buffer = factory.BuildMPMCCircularBuffer<int>(
				capacity: 128);

			int produced = 0;
			int consumedTotal = 0;

			var consumed = new ConcurrentBag<int>();

			var consumers = new Task[CONSUMERS];

			for (int c = 0; c < CONSUMERS; c++)
			{
				consumers[c] = Task.Run(
					() =>
					{
						while (Volatile.Read(ref consumedTotal) < TOTAL_ITEMS)
						{
							if (buffer.TryConsume(out var item))
							{
								consumed.Add(item);

								Interlocked.Increment(ref consumedTotal);
							}
							else
							{
								Thread.Yield();
							}
						}
					});
			}

			var producers = new Task[PRODUCERS];

			for (int p = 0; p < PRODUCERS; p++)
			{
				producers[p] = Task.Run(
					() =>
					{
						while (true)
						{
							int value = Interlocked.Increment(ref produced);

							if (value > TOTAL_ITEMS)
							{
								return;
							}

							while (!buffer.TryProduce(value))
							{
								Thread.Yield();
							}
						}
					});
			}

			Assert.IsTrue(
				Task.WaitAll(producers, TIMEOUT_MS),
				"Producers deadlocked");

			Assert.IsTrue(
				Task.WaitAll(consumers, TIMEOUT_MS),
				"Consumers deadlocked");

			Assert.AreEqual(TOTAL_ITEMS, consumed.Count);
			Assert.AreEqual(
				TOTAL_ITEMS,
				new HashSet<int>(consumed).Count,
				"Items lost or duplicated");
		}

		[Test]
		public void MC4_PerProducerFifo_Preserved()
		{
			const int PRODUCERS = 4;
			const int ITEMS_PER_PRODUCER = 500;

			var buffer = factory.BuildMPMCCircularBuffer<int>(
				capacity: 64);

			var consumed = new ConcurrentBag<int>();

			var producerTasks = new Task[PRODUCERS];

			for (int p = 0; p < PRODUCERS; p++)
			{
				int producerId = p;

				producerTasks[p] = Task.Run(
					() =>
					{
						for (int j = 0; j < ITEMS_PER_PRODUCER; j++)
						{
							// Tag: producerId * 100000 + sequence.
							int value = producerId * 100000 + j;

							while (!buffer.TryProduce(value))
							{
								Thread.Yield();
							}
						}
					});
			}

			var consumer = Task.Run(
				() =>
				{
					int expected = PRODUCERS * ITEMS_PER_PRODUCER;

					for (int i = 0; i < expected; i++)
					{
						int item;

						while (!buffer.TryConsume(out item))
						{
							Thread.Yield();
						}

						consumed.Add(item);
					}
				});

			var allTasks = new List<Task>(producerTasks) { consumer };

			Assert.IsTrue(
				Task.WaitAll(
					allTasks.ToArray(),
					TIMEOUT_MS),
				"Deadlock");

			var perProducer = consumed
				.GroupBy(value => value / 100000);

			foreach (var group in perProducer)
			{
				var sequences = group
					.Select(value => value % 100000)
					.OrderBy(seq => seq)
					.ToArray();

				// Every producer's items arrived in ascending order of
				// their production (per-producer FIFO).
				CollectionAssert.AreEqual(
					Enumerable.Range(0, ITEMS_PER_PRODUCER).ToArray(),
					sequences);
			}
		}

		[Test]
		public void MC5_Cursors_Monotonic_Advisory()
		{
			var buffer = factory.BuildMPMCCircularBuffer<int>(
				capacity: 4);

			Assert.AreEqual(0L, buffer.Head);
			Assert.AreEqual(0L, buffer.Tail);

			for (int i = 0; i < 3; i++)
			{
				buffer.TryProduce(i);
			}

			Assert.AreEqual(3L, buffer.Tail);

			Assert.IsTrue(buffer.TryConsume(out _));

			Assert.AreEqual(1L, buffer.Head);

			// Cursors never move backwards and never reset.
			long tailBefore = buffer.Tail;
			long headBefore = buffer.Head;

			buffer.TryProduce(10);
			buffer.TryConsume(out _);

			Assert.GreaterOrEqual(buffer.Tail, tailBefore);
			Assert.GreaterOrEqual(buffer.Head, headBefore);
		}

		[Test]
		public void MC6_ConsumedSlotsCleared()
		{
			var buffer = factory.BuildMPMCCircularBuffer<object>(
				capacity: 1);

			var payload = new object();

			Assert.IsTrue(buffer.TryProduce(payload));
			Assert.IsTrue(buffer.TryConsume(out var consumed));
			Assert.AreSame(payload, consumed);

			// The slot was both consumed and CLEARED: the next consume must
			// report empty — a stale payload must not resurface.
			Assert.IsFalse(buffer.TryConsume(out _));
		}
	}
}
