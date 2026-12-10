using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Collections;
using HereticalSolutions.Collections.Concurrent.Factories;
using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// Concurrent snapshot enumerable ownership (CS1–CS7).
	///
	/// CT3 already covers fresh <c>All</c> enumerations during a write. These
	/// cases pin the complementary ownership properties: two enumerators
	/// taken from ONE captured enumerable instance advance independently
	/// (struct and boxed paths), a captured snapshot never changes when the
	/// live tree is mutated, the snapshot is materialized (not a live view),
	/// and the set/map snapshots stay consistent while writers interleave.
	/// The concurrent cases are bounded property pins (fixed thread/item
	/// counts, a hard timeout) except CS4/CS5/CS6, whose oracle is exact: a
	/// captured snapshot is immutable, so every reader must observe exactly
	/// its content regardless of writer activity.
	/// </summary>
	public class ConcurrentSnapshotTests
	{
		private const int TIMEOUT_MS = 30000;

		private static readonly ConcurrentCollectionFactory factory =
			new ConcurrentCollectionFactory(
				new CollectionFactory(
					new PoolCoreFactory(),
					null),
				null);

		private static IBPlusTree<int> BuildAndFillSet(
			int count)
		{
			var tree = factory.BuildConcurrentBPlusTree<int>();

			for (int i = 0; i < count; i++)
			{
				tree.Insert(i);
			}

			return tree;
		}

		[Test]
		public void CS1_StructEnumerators_FromOneCapturedEnumerable_AreIndependent()
		{
			const int COUNT = 256;

			var tree = BuildAndFillSet(COUNT);

			var shared = tree.All;

			var expected = Enumerable.Range(0, COUNT).ToArray();

			// Two enumerators from the SAME enumerable instance must own
			// independent cursor state: interleaving them cannot corrupt
			// either sequence.
			var first = shared.GetEnumerator();

			var second = shared.GetEnumerator();

			var firstSequence = new List<int>();

			var secondSequence = new List<int>();

			while (true)
			{
				bool firstMoved = first.MoveNext();

				bool secondMoved = second.MoveNext();

				Assert.AreEqual(
					firstMoved,
					secondMoved,
					"Independent enumerators disagreed on completion");

				if (!firstMoved)
				{
					break;
				}

				Assert.AreEqual(
					first.Current,
					second.Current,
					"Interleaved enumerators observed different values");

				firstSequence.Add(first.Current);

				secondSequence.Add(second.Current);
			}

			CollectionAssert.AreEqual(expected, firstSequence);

			CollectionAssert.AreEqual(expected, secondSequence);

			tree.Dispose();
		}

		[Test]
		public void CS2_BoxedEnumerators_FromOneCapturedEnumerable_AreIndependent()
		{
			const int COUNT = 256;

			var tree = BuildAndFillSet(COUNT);

			// The explicit interface path boxes the enumerable once; each
			// GetEnumerator() on that single boxed instance must still return
			// an independent boxed enumerator (the LINQ/debug path).
			var boxed = (IEnumerable<int>)tree.All;

			var expected = Enumerable.Range(0, COUNT).ToArray();

			var first = boxed.GetEnumerator();

			var second = boxed.GetEnumerator();

			var firstSequence = new List<int>();

			var secondSequence = new List<int>();

			while (true)
			{
				bool firstMoved = first.MoveNext();

				bool secondMoved = second.MoveNext();

				Assert.AreEqual(
					firstMoved,
					secondMoved,
					"Independent boxed enumerators disagreed on completion");

				if (!firstMoved)
				{
					break;
				}

				Assert.AreEqual(
					first.Current,
					second.Current,
					"Interleaved boxed enumerators observed different values");

				firstSequence.Add(first.Current);

				secondSequence.Add(second.Current);
			}

			CollectionAssert.AreEqual(expected, firstSequence);

			CollectionAssert.AreEqual(expected, secondSequence);

			tree.Dispose();
		}

		[Test]
		public void CS3_CapturedSnapshot_IsMaterialized_NotALiveView()
		{
			const int COUNT = 128;

			const int REPLACEMENT_BASE = 10000;

			var tree = BuildAndFillSet(COUNT);

			// Capture the snapshot, then mutate (clear + refill) the live
			// tree. The captured enumerable must keep yielding its own
			// materialized contents; a second capture reflects the new state.
			var captured = tree.All;

			tree.Clear();

			for (int i = 0; i < COUNT; i++)
			{
				tree.Insert(REPLACEMENT_BASE + i);
			}

			var recaptured = tree.All;

			CollectionAssert.AreEqual(
				Enumerable.Range(0, COUNT).ToArray(),
				captured.ToArray(),
				"A captured snapshot changed when the live tree was mutated");

			CollectionAssert.AreEqual(
				Enumerable.Range(REPLACEMENT_BASE, COUNT).ToArray(),
				recaptured.ToArray(),
				"A fresh capture did not reflect the current tree state");

			tree.Dispose();
		}

		[Test]
		public void CS4_Readers_SharingOneCapturedSnapshot_SeeFixedContent_DuringWrites()
		{
			const int COUNT = 256;

			const int REPLACEMENT_BASE = 100000;

			const int READERS = 4;

			var tree = BuildAndFillSet(COUNT);

			// Snapshot taken BEFORE any writer starts; its content is fixed.
			var shared = tree.All;

			var expected = Enumerable.Range(0, COUNT).ToArray();

			int readersStarted = 0;

			long enumerations = 0;

			var stopSignal = new ManualResetEventSlim(
				false);

			var readers = new Task[READERS];

			for (int r = 0; r < READERS; r++)
			{
				readers[r] = Task.Run(
					() =>
					{
						bool signalled = false;

						while (!stopSignal.IsSet)
						{
							// Struct path: the SAME shared instance,
							// a fresh enumerator every iteration.
							var viaStruct = new List<int>(COUNT);

							foreach (var key in shared)
							{
								viaStruct.Add(key);
							}

							CollectionAssert.AreEqual(
								expected,
								viaStruct,
								"A shared snapshot changed under concurrent writes (struct path)");

							// Boxed path over the SAME shared instance.
							CollectionAssert.AreEqual(
								expected,
								((IEnumerable<int>)shared).ToArray(),
								"A shared snapshot changed under concurrent writes (boxed path)");

							Interlocked.Increment(ref enumerations);

							if (!signalled)
							{
								signalled = true;

								Interlocked.Increment(ref readersStarted);
							}
						}
					});
			}

			var writer = Task.Run(
				() =>
				{
					var spinStart = Environment.TickCount;

					while (Volatile.Read(ref readersStarted) < READERS)
					{
						if (Environment.TickCount - spinStart > TIMEOUT_MS)
						{
							throw new InvalidOperationException(
								"READERS NEVER STARTED");
						}

						Thread.Yield();
					}

					for (int i = 0; i < COUNT; i++)
					{
						tree.Remove(i);
					}

					tree.Clear();

					for (int i = 0; i < COUNT; i++)
					{
						tree.Insert(REPLACEMENT_BASE + i);
					}
				});

			Assert.IsTrue(
				writer.Wait(TIMEOUT_MS),
				"Writer deadlocked behind in-flight enumerations");

			stopSignal.Set();

			Assert.IsTrue(
				Task.WaitAll(readers, TIMEOUT_MS),
				"Readers deadlocked");

			Assert.Greater(
				Interlocked.Read(ref enumerations),
				0);

			// The live tree now holds the replacement window; the shared
			// snapshot never did.
			CollectionAssert.AreEqual(
				Enumerable.Range(REPLACEMENT_BASE, COUNT).ToArray(),
				tree.All.ToArray());

			tree.Dispose();
		}

		[Test]
		public void CS5_MapSnapshots_KeysAndValues_StayConsistent_DuringWrites()
		{
			const int COUNT = 256;

			const int REPLACEMENT_BASE = 100000;

			var map = factory.BuildConcurrentBPlusTreeMap<int, string>();

			for (int i = 0; i < COUNT; i++)
			{
				map.Insert(i, ValueFor(i));
			}

			var keys = map.AllKeys;

			var values = map.AllValues;

			var expectedKeys = Enumerable.Range(0, COUNT).ToArray();

			var expectedValues = expectedKeys.Select(ValueFor).ToArray();

			// Positional correspondence: AllValues is in ascending key order,
			// so key[i] must map to value[i].
			var capturedKeys = keys.ToArray();

			var capturedValues = values.ToArray();

			CollectionAssert.AreEqual(expectedKeys, capturedKeys);

			CollectionAssert.AreEqual(expectedValues, capturedValues);

			int readersStarted = 0;

			long enumerations = 0;

			var stopSignal = new ManualResetEventSlim(
				false);

			var readers = new Task[4];

			for (int r = 0; r < readers.Length; r++)
			{
				readers[r] = Task.Run(
					() =>
					{
						bool signalled = false;

						while (!stopSignal.IsSet)
						{
							var readerKeys = keys.ToArray();

							var readerValues = values.ToArray();

							CollectionAssert.AreEqual(
								expectedKeys,
								readerKeys,
								"Map keys snapshot changed under concurrent writes");

							CollectionAssert.AreEqual(
								expectedValues,
								readerValues,
								"Map values snapshot changed under concurrent writes");

							CollectionAssert.AreEqual(
								expectedValues,
								readerKeys.Select(ValueFor).ToArray(),
								"Key/value snapshots disagreed on order");

							Interlocked.Increment(ref enumerations);

							if (!signalled)
							{
								signalled = true;

								Interlocked.Increment(ref readersStarted);
							}
						}
					});
			}

			var writer = Task.Run(
				() =>
				{
					var spinStart = Environment.TickCount;

					while (Volatile.Read(ref readersStarted) < readers.Length)
					{
						if (Environment.TickCount - spinStart > TIMEOUT_MS)
						{
							throw new InvalidOperationException(
								"READERS NEVER STARTED");
						}

						Thread.Yield();
					}

					for (int i = 0; i < COUNT; i++)
					{
						map.Remove(i);
					}

					map.Clear();

					for (int i = 0; i < COUNT; i++)
					{
						map.Insert(REPLACEMENT_BASE + i, ValueFor(REPLACEMENT_BASE + i));
					}
				});

			Assert.IsTrue(
				writer.Wait(TIMEOUT_MS),
				"Writer deadlocked behind in-flight enumerations");

			stopSignal.Set();

			Assert.IsTrue(
				Task.WaitAll(readers, TIMEOUT_MS),
				"Readers deadlocked");

			Assert.Greater(
				Interlocked.Read(ref enumerations),
				0);

			map.Dispose();
		}

		[Test]
		public void CS6_FreshSnapshots_DuringSequentialInserts_EqualTheirSequentialPrefix()
		{
			const int COUNT = 512;

			var tree = factory.BuildConcurrentBPlusTree<int>();

			int readersStarted = 0;

			long enumerations = 0;

			var stopSignal = new ManualResetEventSlim(
				false);

			var readers = new Task[4];

			for (int r = 0; r < readers.Length; r++)
			{
				readers[r] = Task.Run(
					() =>
					{
						bool signalled = false;

						while (!stopSignal.IsSet)
						{
							// A single writer inserts 0..COUNT-1 in order, so
							// at any linearization point the tree is exactly
							// { 0 .. k-1 }: every snapshot must equal its own
							// ascending prefix, with no gap and no duplicate.
							var snapshot = tree.All.ToArray();

							CollectionAssert.AreEqual(
								Enumerable.Range(0, snapshot.Length).ToArray(),
								snapshot,
								"A snapshot was not the exact sequential prefix of the tree");

							Interlocked.Increment(ref enumerations);

							if (!signalled)
							{
								signalled = true;

								Interlocked.Increment(ref readersStarted);
							}
						}
					});
			}

			var writer = Task.Run(
				() =>
				{
					var spinStart = Environment.TickCount;

					while (Volatile.Read(ref readersStarted) < readers.Length)
					{
						if (Environment.TickCount - spinStart > TIMEOUT_MS)
						{
							throw new InvalidOperationException(
								"READERS NEVER STARTED");
						}

						Thread.Yield();
					}

					for (int i = 0; i < COUNT; i++)
					{
						tree.Insert(i);
					}
				});

			Assert.IsTrue(
				writer.Wait(TIMEOUT_MS),
				"Writer deadlocked");

			stopSignal.Set();

			Assert.IsTrue(
				Task.WaitAll(readers, TIMEOUT_MS),
				"Readers deadlocked");

			Assert.Greater(
				Interlocked.Read(ref enumerations),
				0);

			CollectionAssert.AreEqual(
				Enumerable.Range(0, COUNT).ToArray(),
				tree.All.ToArray());

			tree.Dispose();
		}

		[Test]
		public void CS7_SnapshotEnumerables_ExposeNoCallerMutableArray()
		{
			// The snapshot array is held in a private field and is not
			// reachable through any public property/field, so a caller cannot
			// mutate (or alias) the snapshot that other readers receive. This
			// pins the public surface that makes the shared-snapshot
			// ownership safe.
			var publicInstanceFields =
				BindingFlags.Public | BindingFlags.Instance;

			Assert.IsEmpty(
				typeof(BPlusTreeEnumerable<int>).GetProperties(publicInstanceFields),
				"BPlusTreeEnumerable exposes a public property that could leak its snapshot");

			Assert.IsEmpty(
				typeof(BPlusTreeEnumerable<int>).GetFields(publicInstanceFields),
				"BPlusTreeEnumerable exposes a public field that could leak its snapshot");

			Assert.IsEmpty(
				typeof(BPlusTreeMapKeyEnumerable<int, string>).GetProperties(publicInstanceFields),
				"BPlusTreeMapKeyEnumerable exposes a public property that could leak its snapshot");

			Assert.IsEmpty(
				typeof(BPlusTreeMapKeyEnumerable<int, string>).GetFields(publicInstanceFields),
				"BPlusTreeMapKeyEnumerable exposes a public field that could leak its snapshot");

			Assert.IsEmpty(
				typeof(BPlusTreeMapValueEnumerable<int, string>).GetProperties(publicInstanceFields),
				"BPlusTreeMapValueEnumerable exposes a public property that could leak its snapshot");

			Assert.IsEmpty(
				typeof(BPlusTreeMapValueEnumerable<int, string>).GetFields(publicInstanceFields),
				"BPlusTreeMapValueEnumerable exposes a public field that could leak its snapshot");
		}

		private static string ValueFor(
			int key) =>
			$"v{key}";
	}
}
