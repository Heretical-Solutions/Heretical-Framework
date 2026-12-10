using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.Tests
{
	/// <summary>
	/// Thread-safety tests for the concurrent bag guard: parallel hammer
	/// keeps Count and contents consistent; compound operations are atomic.
	/// </summary>
	[TestFixture]
	public class ConcurrentBagTests
	{
		private static IConcurrentBagFactory CreateFactory()
		{
			return new ConcurrentBagFactory(
				new BagFactory(),
				new NonAllocBagFactory());
		}

		[Test]
		public void ParallelPushPop_DisjointItems_FinalStateConsistent()
		{
			var bag = CreateFactory()
				.BuildConcurrentNonAllocLinkedListBag<string>();

			const int THREADS = 8;

			const int ITEMS_PER_THREAD = 250;

			// Phase 1: all threads push disjoint items.
			var pushTasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < ITEMS_PER_THREAD; i++)
					{
						Assert.IsTrue(
							bag.Push($"thread{thread}-item{i}"));
					}
				}))
				.ToArray();

			Task.WaitAll(pushTasks);

			Assert.AreEqual(
				THREADS * ITEMS_PER_THREAD,
				bag.Count);

			// Phase 2: all threads pop their own items back.
			var popTasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < ITEMS_PER_THREAD; i++)
					{
						Assert.IsTrue(
							bag.Pop($"thread{thread}-item{i}"));
					}
				}))
				.ToArray();

			Task.WaitAll(popTasks);

			Assert.AreEqual(0, bag.Count);
		}

		[Test]
		public void RacingPop_SameItem_ExactlyOneSucceeds()
		{
			var bag = CreateFactory()
				.BuildConcurrentLinkedListBag<string>();

			bag.Push("contended");

			const int RACERS = 16;

			int successCount = 0;

			var barrier = new Barrier(RACERS);

			var tasks = Enumerable
				.Range(0, RACERS)
				.Select(_ => Task.Run(() =>
				{
					barrier.SignalAndWait();

					if (bag.Pop("contended"))
					{
						Interlocked.Increment(ref successCount);
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.AreEqual(
				1,
				successCount,
				"Exactly one racer may pop the contended item");

			Assert.AreEqual(0, bag.Count);
		}

		[Test]
		public void ParallelPushPeekPop_KeepsCountNonNegative()
		{
			var bag = CreateFactory()
				.BuildConcurrentLinkedListBag<int>();

			const int THREADS = 8;

			var tasks = Enumerable
				.Range(0, THREADS)
				.Select(thread => Task.Run(() =>
				{
					for (int i = 0; i < 500; i++)
					{
						bag.Push(thread);

						bag.Peek(out _);

						bag.Pop(thread);
					}
				}))
				.ToArray();

			Task.WaitAll(tasks);

			Assert.GreaterOrEqual(bag.Count, 0);

			// Every pushed value was popped by the same thread; leftovers
			// may only come from peek racing — count must be exact here:
			Assert.AreEqual(0, bag.Count);
		}
	}
}
