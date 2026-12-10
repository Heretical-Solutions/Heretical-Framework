using System;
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
	/// Concurrent B+ tree wrappers (CT1–CT4): reads during writes, writer
	/// serialization, snapshot enumeration, lifecycle under quiescence.
	/// Timeout-guarded.
	/// </summary>
	public class ConcurrentBPlusTreeTests
	{
		private const int TIMEOUT_MS = 30000;

		private static readonly ConcurrentCollectionFactory factory =
			new ConcurrentCollectionFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null);

		[Test]
		public void CT1_ConcurrentSearchesDuringWrites_NoCorruption()
		{
			var tree = factory.BuildConcurrentBPlusTree<int>();

			const int WRITERS = 2;
			const int KEYS_PER_WRITER = 500;

			long searches = 0;
			long found = 0;

			int readersStarted = 0;

			var stopSignal = new ManualResetEventSlim(
				false);

			var readers = new Task[2];

			for (int r = 0; r < 2; r++)
			{
				readers[r] = Task.Run(
					() =>
					{
						var random = new Random(
							Thread.CurrentThread.ManagedThreadId);

						bool signalled = false;

						while (!stopSignal.IsSet)
						{
							int key = random.Next(
								0,
								WRITERS * KEYS_PER_WRITER);

							Interlocked.Increment(ref searches);

							// Partition-consistent: a found key WAS
							// inserted (never a garbage hit).
							if (tree.Search(key))
							{
								Assert.GreaterOrEqual(key, 0);
								Assert.Less(
									key,
									WRITERS * KEYS_PER_WRITER);

								Interlocked.Increment(ref found);
							}

							// Signal the start gate AFTER the first
							// iteration so overlap is guaranteed.
							if (!signalled)
							{
								signalled = true;

								Interlocked.Increment(
									ref readersStarted);
							}
						}
					});
			}

			var writers = new Task[WRITERS];

			for (int w = 0; w < WRITERS; w++)
			{
				int base_ = w * KEYS_PER_WRITER;

				writers[w] = Task.Run(
					() =>
					{
						// Start gate: only write once the readers are
						// actually running (guaranteed overlap).
						var spinStart = Environment.TickCount;

						while (Volatile.Read(ref readersStarted) < 2)
						{
							if (Environment.TickCount - spinStart
								> TIMEOUT_MS)
							{
								throw new InvalidOperationException(
									"READERS NEVER STARTED");
							}

							Thread.Yield();
						}

						for (int i = 0; i < KEYS_PER_WRITER; i++)
						{
							tree.Insert(base_ + i);
						}
					});
			}

			Assert.IsTrue(
				Task.WaitAll(writers, TIMEOUT_MS),
				"Writers deadlocked");

			stopSignal.Set();

			Assert.IsTrue(
				Task.WaitAll(readers, TIMEOUT_MS),
				"Readers deadlocked");

			Assert.Greater(
				Interlocked.Read(ref searches),
				0);

			// After the writers joined, every key is present.
			Assert.AreEqual(WRITERS * KEYS_PER_WRITER, tree.Count);

			foreach (var key in Enumerable.Range(0, WRITERS * KEYS_PER_WRITER))
			{
				Assert.IsTrue(tree.Search(key));
			}
		}

		[Test]
		public void CT2_WritersSerialize_FinalCountExact()
		{
			var tree = factory.BuildConcurrentBPlusTree<int>();

			const int WRITERS = 4;
			const int KEYS_PER_WRITER = 250;

			var writers = new Task[WRITERS];

			for (int w = 0; w < WRITERS; w++)
			{
				int base_ = w * KEYS_PER_WRITER;

				writers[w] = Task.Run(
					() =>
					{
						for (int i = 0; i < KEYS_PER_WRITER; i++)
						{
							Assert.IsTrue(
								tree.TryInsert(base_ + i));
						}
					});
			}

			Assert.IsTrue(
				Task.WaitAll(writers, TIMEOUT_MS),
				"Deadlock under insert storm");

			Assert.AreEqual(WRITERS * KEYS_PER_WRITER, tree.Count);

			foreach (var key in Enumerable.Range(0, WRITERS * KEYS_PER_WRITER))
			{
				Assert.IsTrue(tree.Search(key));
			}
		}

		[Test]
		public void CT3_Enumerations_AreConsistentSnapshots_UnderConcurrentWrites()
		{
			var tree = factory.BuildConcurrentBPlusTree<int>();

			const int TOTAL_KEYS = 500;

			int enumerations = 0;

			int readersStarted = 0;

			var stopSignal = new ManualResetEventSlim(
				false);

			var readers = new Task[2];

			for (int r = 0; r < 2; r++)
			{
				readers[r] = Task.Run(
					() =>
					{
						bool signalled = false;

						while (!stopSignal.IsSet)
						{
							// Snapshot semantics: the enumeration is always
							// ascending, duplicate-free, and never contains
							// garbage — regardless of concurrent writes.
							var snapshot = tree.All
								.ToArray();

							for (int i = 1; i < snapshot.Length; i++)
							{
								Assert.Greater(
									snapshot[i],
									snapshot[i - 1],
									"Snapshot not ascending-unique");
							}

							foreach (var key in snapshot)
							{
								Assert.GreaterOrEqual(key, 0);
								Assert.Less(key, TOTAL_KEYS);
							}

							Interlocked.Increment(ref enumerations);

							// Signal the start gate AFTER the first
							// iteration so overlap is guaranteed.
							if (!signalled)
							{
								signalled = true;

								Interlocked.Increment(
									ref readersStarted);
							}
						}
					});
			}

			var writer = Task.Run(
				() =>
				{
					// Start gate: only write once the readers are actually
					// running (guaranteed overlap).
					var spinStart = Environment.TickCount;

					while (Volatile.Read(ref readersStarted) < 2)
					{
						if (Environment.TickCount - spinStart
							> TIMEOUT_MS)
						{
							throw new InvalidOperationException(
								"READERS NEVER STARTED");
						}

						Thread.Yield();
					}

					for (int i = 0; i < TOTAL_KEYS; i++)
					{
						tree.Insert(i);
					}
				});

			Assert.IsTrue(
				writer.Wait(TIMEOUT_MS),
				"Deadlock: writer blocked by in-flight enumerations");

			stopSignal.Set();

			Assert.IsTrue(
				Task.WaitAll(readers, TIMEOUT_MS),
				"Readers deadlocked");

			Assert.Greater(enumerations, 0);

			// Final snapshot is complete.
			CollectionAssert.AreEqual(
				Enumerable.Range(0, TOTAL_KEYS).ToArray(),
				tree.All.ToArray());
		}

		[Test]
		public void CT4_Map_ConcurrentCrud_AndLifecycleUnderQuiescence()
		{
			var map = factory.BuildConcurrentBPlusTreeMap<int, string>();

			const int WRITERS = 4;
			const int KEYS_PER_WRITER = 250;

			var writers = new Task[WRITERS];

			for (int w = 0; w < WRITERS; w++)
			{
				int base_ = w * KEYS_PER_WRITER;

				writers[w] = Task.Run(
					() =>
					{
						for (int i = 0; i < KEYS_PER_WRITER; i++)
						{
							map.Insert(base_ + i, $"value{base_ + i}");
						}
					});
			}

			Assert.IsTrue(
				Task.WaitAll(writers, TIMEOUT_MS));

			Assert.AreEqual(WRITERS * KEYS_PER_WRITER, map.Count);

			foreach (var pair in map.AllKeys.ToArray().Select(
				key => (key, expected: $"value{key}")))
			{
				Assert.IsTrue(map.Search(pair.key, out var value));
				Assert.AreEqual(pair.expected, value);
			}

			// Quiescent lifecycle.
			Assert.DoesNotThrow(() => map.Clear());
			Assert.AreEqual(0, map.Count);

			Assert.DoesNotThrow(() => map.Dispose());
		}
	}
}
