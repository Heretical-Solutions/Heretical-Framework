using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Tests
{
	/// <summary>
	/// Thread-safety tests for the concurrent map guard: parallel hammer
	/// keeps both directions consistent; compound operations are atomic.
	/// </summary>
	[TestFixture]
	public class ConcurrentBidirectionalMapTests
	{
		private static IConcurrentBidirectionalMapFactory CreateFactory()
		{
			return new ConcurrentBidirectionalMapFactory(
				new BidirectionalMapFactory(null));
		}

		[Test]
		public void ParallelTryAddTryRemove_DisjointPairs_FinalStateConsistent()
		{
			var map = CreateFactory()
				.BuildConcurrentDictionaryBidirectionalMap<string, int>();

			const int THREADS = 8;

			const int PAIRS_PER_THREAD = 250;

			// Phase 1: all threads add disjoint pairs.
			var addTasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < PAIRS_PER_THREAD; i++)
					{
						Assert.IsTrue(
							map.TryAdd(
								$"thread{thread}-left{i}",
								thread * PAIRS_PER_THREAD + i));
					}
				}))
				.ToArray();

			Task.WaitAll(addTasks);

			Assert.AreEqual(
				THREADS * PAIRS_PER_THREAD,
				map.Count);

			// Spot-check both directions.
			Assert.AreEqual(
				3 * PAIRS_PER_THREAD + 42,
				map.GetRight("thread3-left42"));

			Assert.AreEqual(
				"thread3-left42",
				map.GetLeft(3 * PAIRS_PER_THREAD + 42));

			// Phase 2: all threads remove their own pairs.
			var removeTasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < PAIRS_PER_THREAD; i++)
					{
						Assert.IsTrue(
							map.TryRemoveByLeft(
								$"thread{thread}-left{i}"));
					}
				}))
				.ToArray();

			Task.WaitAll(removeTasks);

			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void RacingTryAdd_SamePair_ExactlyOneSucceeds()
		{
			var map = CreateFactory()
				.BuildConcurrentDictionaryBidirectionalMap<string, int>();

			const int RACERS = 16;

			int successCount = 0;

			var barrier = new Barrier(RACERS);

			var tasks = Enumerable
				.Range(0, RACERS)
				.Select(_ => Task.Run(() =>
				{
					barrier.SignalAndWait();

					if (map.TryAdd("contended", 42))
					{
						Interlocked.Increment(ref successCount);
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.AreEqual(
				1,
				successCount,
				"Exactly one racer may add the contended pair");

			// The winner's pair is intact on both sides.
			Assert.AreEqual(42, map.GetRight("contended"));
			Assert.AreEqual("contended", map.GetLeft(42));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void ParallelReadWrite_KeepsBothDirectionsConsistent()
		{
			var map = CreateFactory()
				.BuildConcurrentDictionaryBidirectionalMap<int, int>();

			const int PAIRS = 500;

			for (int i = 0; i < PAIRS; i++)
			{
				map.TryAdd(i, i * 10);
			}

			const int THREADS = 8;

			var tasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = thread; i < PAIRS; i += THREADS)
					{
						if (map.TryGetRight(i, out var right))
						{
							Assert.AreEqual(i * 10, right);
						}

						if (map.TryGetLeft(i * 10, out var left))
						{
							Assert.AreEqual(i, left);
						}

						map.AddOrUpdateByLeft(i, i * 10);
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.AreEqual(PAIRS, map.Count);

			for (int i = 0; i < PAIRS; i++)
			{
				Assert.AreEqual(i * 10, map.GetRight(i));
				Assert.AreEqual(i, map.GetLeft(i * 10));
			}
		}
	}
}
