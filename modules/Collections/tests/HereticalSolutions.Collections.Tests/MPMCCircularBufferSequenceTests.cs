using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Collections.Concurrent;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// MPMC ring buffer slot-sequence correctness (MS1–MS7).
	///
	/// MS1 is deterministic: a serialized single-threaded reference model
	/// is driven with the same operations and every return value /
	/// delivered element / counter is compared to it, across every slot
	/// generation and the full/empty boundaries. MS2 (wraparound) and MS3
	/// (full/empty) are deterministic single-threaded boundary pins.
	///
	/// MS4, MS5 and MS7 are THREADED PROPERTY PINS: bounded (fixed thread
	/// counts, fixed item counts, a hard timeout) and asserting strict
	/// properties (element conservation, per-producer FIFO, final state),
	/// but able to pass without ever hitting the relevant race, so they are
	/// not single-interleaving proofs. MS4 is the discriminator and is
	/// statistical: it relies on the scheduler to widen a producer's
	/// publish window.
	/// </summary>
	public class MPMCCircularBufferSequenceTests
	{
		private const int TIMEOUT_MS = 60000;

		/// <summary>
		/// Large value payload: widens the slot write so a producer that
		/// has reserved a position but not yet published is more likely
		/// to be overtaken, which is exactly the defect MS4 targets.
		/// </summary>
		private struct Payload
		{
			public long Tag;

			public long P0;

			public long P1;

			public long P2;

			public long P3;

			public long P4;

			public long P5;

			public long P6;

			public long P7;

			public long P8;

			public long P9;

			public long P10;

			public long P11;

			public long P12;

			public long P13;

			public long P14;

			public Payload(long tag)
			{
				Tag = tag;

				P0 = 0;
				P1 = 0;
				P2 = 0;
				P3 = 0;
				P4 = 0;
				P5 = 0;
				P6 = 0;
				P7 = 0;
				P8 = 0;
				P9 = 0;
				P10 = 0;
				P11 = 0;
				P12 = 0;
				P13 = 0;
				P14 = 0;
			}
		}

		private static MPMCCircularBuffer<T> Build<T>(int capacity)
		{
			return new MPMCCircularBuffer<T>(
				new T[capacity]);
		}

		// ------------------------------------------------------------------
		// MS1 — scripted operations vs a serialized reference model.
		// ------------------------------------------------------------------

		[TestCase(1)]
		[TestCase(2)]
		[TestCase(3)]
		[TestCase(4)]
		public void MS1_ScriptedOperations_MatchReferenceModel(
			int capacity)
		{
			var buffer = Build<int>(capacity);

			// The oracle: a plain FIFO queue holding exactly the elements
			// the buffer should currently hold, in order.
			var model = new Queue<int>();

			var random = new Random(1729 + capacity);

			int nextValue = 0;

			long produced = 0;
			long consumed = 0;

			int operations = capacity * 10 + 60;

			for (int operation = 0; operation < operations; operation++)
			{
				bool produce;

				if (model.Count == 0)
				{
					produce = true;
				}
				else if (model.Count == capacity)
				{
					produce = false;
				}
				else
				{
					produce = random.Next(2) == 0;
				}

				if (produce)
				{
					int value = nextValue++;

					bool expectedProduce = model.Count < capacity;

					bool produced_ = buffer.TryProduce(value);

					Assert.AreEqual(
						expectedProduce,
						produced_,
						$"TryProduce({value}) at op {operation}, capacity {capacity}");

					if (produced_)
					{
						model.Enqueue(value);

						produced++;
					}
				}
				else
				{
					bool expectedConsume = model.Count > 0;

					bool consumed_ = buffer.TryConsume(out var item);

					Assert.AreEqual(
						expectedConsume,
						consumed_,
						$"TryConsume at op {operation}, capacity {capacity}");

					if (consumed_)
					{
						int expected = model.Dequeue();

						Assert.AreEqual(
							expected,
							item,
							$"FIFO order at op {operation}, capacity {capacity}");

						consumed++;
					}
				}

				// Single-threaded: the advisory counters must be exact.
				Assert.AreEqual(
					model.Count,
					buffer.Count,
					$"Count at op {operation}, capacity {capacity}");

				Assert.AreEqual(
					produced,
					buffer.Tail,
					$"Tail at op {operation}, capacity {capacity}");

				Assert.AreEqual(
					consumed,
					buffer.Head,
					$"Head at op {operation}, capacity {capacity}");
			}

			// Drain the remainder and confirm the tail of the sequence.
			while (buffer.TryConsume(out var item))
			{
				Assert.AreEqual(
					model.Dequeue(),
					item,
					$"drain order, capacity {capacity}");

				consumed++;
			}

			Assert.AreEqual(
				0,
				model.Count,
				$"model not drained, capacity {capacity}");

			Assert.AreEqual(
				0,
				buffer.Count,
				$"buffer not drained, capacity {capacity}");
		}

		// ------------------------------------------------------------------
		// MS2 — wraparound across several full cycles.
		// ------------------------------------------------------------------

		[Test]
		public void MS2_WrapAcrossSeveralCycles_NoLossNoDuplication()
		{
			const int CAPACITY = 3;

			var buffer = Build<int>(CAPACITY);

			var delivered = new List<int>();

			int next = 0;

			// Five full cycles, plus a partial sixth: positions reach 2*C several
			// times over, so every slot is reused in more than one generation.
			for (int cycle = 0; cycle < 6; cycle++)
			{
				int batch = cycle == 5
					? 2
					: CAPACITY;

				for (int i = 0; i < batch; i++)
				{
					Assert.IsTrue(
						buffer.TryProduce(next),
						$"produce {next} in cycle {cycle}");

					next++;
				}

				for (int i = 0; i < batch; i++)
				{
					Assert.IsTrue(
						buffer.TryConsume(out var item),
						$"consume in cycle {cycle}");

					delivered.Add(item);
				}

				Assert.AreEqual(
					0,
					buffer.Count,
					$"empty at end of cycle {cycle}");
			}

			CollectionAssert.AreEqual(
				Enumerable.Range(0, delivered.Count).ToArray(),
				delivered,
				"wraparound must preserve FIFO with no loss or duplication");
		}

		// ------------------------------------------------------------------
		// MS3 — full/empty try-semantics pin.
		// ------------------------------------------------------------------

		[Test]
		public void MS3_FullAndEmpty_TrySemantics()
		{
			var buffer = Build<int>(2);

			Assert.IsFalse(
				buffer.TryConsume(out _),
				"empty buffer must report false");

			Assert.IsTrue(buffer.TryProduce(1));
			Assert.IsTrue(buffer.TryProduce(2));

			Assert.IsFalse(
				buffer.TryProduce(3),
				"full buffer must report false");

			Assert.IsTrue(buffer.TryConsume(out var first));
			Assert.AreEqual(1, first);

			Assert.IsTrue(
				buffer.TryProduce(3),
				"produce after a consume must succeed");

			Assert.IsTrue(buffer.TryConsume(out var second));
			Assert.IsTrue(buffer.TryConsume(out var third));

			Assert.AreEqual(2, second);
			Assert.AreEqual(3, third);

			Assert.IsFalse(
				buffer.TryConsume(out _),
				"drained buffer must report false");
		}

		// ------------------------------------------------------------------
		// MS4 — producer/consumer interleaving, element conservation.
		// BOUNDED but STATISTICAL: this is the defect discriminator.
		// ------------------------------------------------------------------

		[TestCase(1)]
		[TestCase(2)]
		[TestCase(4)]
		public void MS4_Interleaving_ElementConservation(
			int capacity)
		{
			const int PRODUCERS = 4;
			const int CONSUMERS = 4;
			const int PER_PRODUCER = 20000;

			int total = PRODUCERS * PER_PRODUCER;

			var buffer = Build<Payload>(capacity);

			// The oracle: every value the producers will create, exactly once.
			var expected = new long[total];

			for (int p = 0; p < PRODUCERS; p++)
			{
				for (int j = 0; j < PER_PRODUCER; j++)
				{
					expected[p * PER_PRODUCER + j] =
						(long)p * 1_000_000L + j;
				}
			}

			var delivered = new ConcurrentBag<long>();

			int producersDone = 0;

			var consumers = new Task[CONSUMERS];

			for (int c = 0; c < CONSUMERS; c++)
			{
				consumers[c] = Task.Run(
					() =>
					{
						while (true)
						{
							if (buffer.TryConsume(out var payload))
							{
								delivered.Add(payload.Tag);

								continue;
							}

							if (Volatile.Read(ref producersDone) == PRODUCERS)
							{
								return;
							}

							Thread.Yield();
						}
					});
			}

			var producers = new Task[PRODUCERS];

			for (int p = 0; p < PRODUCERS; p++)
			{
				int producerId = p;

				producers[p] = Task.Run(
					() =>
					{
						for (int j = 0; j < PER_PRODUCER; j++)
						{
							long tag = (long)producerId * 1_000_000L + j;

							var payload = new Payload(tag);

							while (!buffer.TryProduce(payload))
							{
								Thread.Yield();
							}
						}

						Interlocked.Increment(ref producersDone);
					});
			}

			Assert.IsTrue(
				Task.WaitAll(producers, TIMEOUT_MS),
				$"producers deadlocked, capacity {capacity}");

			Assert.IsTrue(
				Task.WaitAll(consumers, TIMEOUT_MS),
				$"consumers deadlocked, capacity {capacity}");

			var deliveredArray = delivered.ToArray();

			Assert.AreEqual(
				total,
				deliveredArray.Length,
				$"every produced element must be delivered exactly once, capacity {capacity}");

			Assert.AreEqual(
				total,
				new HashSet<long>(deliveredArray).Count,
				$"no element may be lost or duplicated, capacity {capacity}");

			Array.Sort(deliveredArray);

			CollectionAssert.AreEqual(
				expected,
				deliveredArray,
				$"delivered multiset must equal the produced multiset, capacity {capacity}");
		}

		// ------------------------------------------------------------------
		// MS5 — per-producer FIFO.
		// ------------------------------------------------------------------

		[Test]
		public void MS5_PerProducerFifo_Preserved()
		{
			const int PRODUCERS = 4;
			const int ITEMS_PER_PRODUCER = 800;

			var buffer = Build<int>(8);

			var consumed = new ConcurrentBag<int>();

			var producers = new Task[PRODUCERS];

			for (int p = 0; p < PRODUCERS; p++)
			{
				int producerId = p;

				producers[p] = Task.Run(
					() =>
					{
						for (int j = 0; j < ITEMS_PER_PRODUCER; j++)
						{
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
					int remaining = PRODUCERS * ITEMS_PER_PRODUCER;

					while (remaining > 0)
					{
						if (buffer.TryConsume(out var item))
						{
							consumed.Add(item);

							remaining--;
						}
						else
						{
							Thread.Yield();
						}
					}
				});

			var all = new List<Task>(producers) { consumer };

			Assert.IsTrue(
				Task.WaitAll(all.ToArray(), TIMEOUT_MS),
				"deadlock");

			foreach (var group in consumed.GroupBy(value => value / 100000))
			{
				var sequences = group
					.Select(value => value % 100000)
					.OrderBy(seq => seq)
					.ToArray();

				CollectionAssert.AreEqual(
					Enumerable.Range(0, ITEMS_PER_PRODUCER).ToArray(),
					sequences,
					$"producer {group.Key} FIFO");
			}
		}

		// ------------------------------------------------------------------
		// MS6 — consumed slots are cleared (no retained reference) across a wrap.
		// ------------------------------------------------------------------

		[Test]
		public void MS6_ConsumedSlotsCleared_AcrossWrap()
		{
			var buffer = Build<object>(2);

			var weak = ProduceAndConsumeThenForget(buffer);

			// Reuse both slots and consume them so the slot that once held the
			// payload is definitely vacated again.
			Assert.IsTrue(buffer.TryProduce(new object()));
			Assert.IsTrue(buffer.TryProduce(new object()));
			Assert.IsTrue(buffer.TryConsume(out _));
			Assert.IsTrue(buffer.TryConsume(out _));

			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();

			Assert.IsFalse(
				weak.IsAlive,
				"a consumed slot must not retain the references it held");
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static WeakReference ProduceAndConsumeThenForget(
			MPMCCircularBuffer<object> buffer)
		{
			var payload = new object();

			var weak = new WeakReference(payload);

			Assert.IsTrue(buffer.TryProduce(payload));
			Assert.IsTrue(buffer.TryConsume(out var consumed));
			Assert.AreSame(payload, consumed);

			return weak;
		}

		// ------------------------------------------------------------------
		// MS7 — concurrent fill/drain leaves the buffer consistent.
		// ------------------------------------------------------------------

		[Test]
		public void MS7_ConcurrentFillDrain_EndsEmptyAndConsistent()
		{
			const int CAPACITY = 4;
			const int TOTAL = 50000;

			var buffer = Build<int>(CAPACITY);

			int produced = 0;
			int consumed = 0;

			var producer = Task.Run(
				() =>
				{
					for (int i = 0; i < TOTAL; i++)
					{
						while (!buffer.TryProduce(i))
						{
							Thread.Yield();
						}

						Interlocked.Increment(ref produced);
					}
				});

			var consumer = Task.Run(
				() =>
				{
					while (Volatile.Read(ref consumed) < TOTAL)
					{
						if (buffer.TryConsume(out _))
						{
							Interlocked.Increment(ref consumed);
						}
						else
						{
							Thread.Yield();
						}
					}
				});

			Assert.IsTrue(
				Task.WaitAll(new[] { producer, consumer }, TIMEOUT_MS),
				"deadlock");

			Assert.AreEqual(TOTAL, produced);
			Assert.AreEqual(TOTAL, consumed);
			Assert.AreEqual(0, buffer.Count, "buffer must end empty");
			Assert.IsFalse(buffer.TryConsume(out _), "nothing left to consume");
		}
	}
}
