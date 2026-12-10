using System;
using System.Runtime.CompilerServices;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.Tests
{
	/// <summary>
	/// NonAlloc-specific tests: node pooling, no-alloc churn and reference
	/// release.
	/// </summary>
	[TestFixture]
	public class NonAllocBagTests
	{
		private static INonAllocBagFactory CreateFactory()
		{
			return new NonAllocBagFactory();
		}

		[Test]
		public void Churn_AfterWarmup_AllocatesNoGCBytes()
		{
			var bag = CreateFactory()
				.BuildNonAllocLinkedListBag<object>();

			var item = new object();

			// Warm up: stock the node pool.
			for (int i = 0; i < 16; i++)
			{
				bag.Push(item);
			}

			for (int i = 0; i < 16; i++)
			{
				bag.Pop(item);
			}

			long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < 1000; i++)
			{
				bag.Push(item);

				bag.Pop(item);
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread()
				- bytesBefore;

			Assert.AreEqual(
				0,
				allocated,
				"Push/pop churn after warm-up must not allocate GC memory");
		}

		[Test]
		public void Enumeration_AllocatesNoGCBytes()
		{
			var bag = CreateFactory()
				.BuildNonAllocLinkedListBag<int>();

			for (int i = 0; i < 8; i++)
			{
				bag.Push(i);
			}

			// Warm up the enumerator path once.
			int warm = 0;

			foreach (var _ in bag.All)
			{
				warm++;
			}

			long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

			int count = 0;

			for (int i = 0; i < 100; i++)
			{
				foreach (var _ in bag.All)
				{
					count++;
				}
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread()
				- bytesBefore;

			Assert.AreEqual(800, count);

			Assert.AreEqual(
				0,
				allocated,
				"Foreach over the concrete-typed All must not allocate GC memory");
		}

		[Test]
		public void RemovedItems_AreNotRetainedByThePool()
		{
			var bag = CreateFactory()
				.BuildNonAllocLinkedListBag<object>();

			var weakReference = PushAndPopTrackable(bag);

			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();

			Assert.IsFalse(
				weakReference.IsAlive,
				"Removed items must not be kept alive by pooled nodes");
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static WeakReference PushAndPopTrackable(
			IBag<object> bag)
		{
			var item = new object();

			bag.Push(item);

			bag.Pop(item);

			return new WeakReference(item);
		}

		[Test]
		public void Clear_OnPopulatedBag_AllowsSubsequentReuse()
		{
			var bag = CreateFactory()
				.BuildNonAllocLinkedListBag<string>();

			for (int i = 0; i < 32; i++)
			{
				bag.Push($"item{i}");
			}

			bag.Clear();

			Assert.AreEqual(0, bag.Count);

			// All nodes were recycled — the bag must keep working normally.
			for (int i = 0; i < 32; i++)
			{
				Assert.IsTrue(bag.Push($"second{i}"));
			}

			Assert.AreEqual(32, bag.Count);

			for (int i = 0; i < 32; i++)
			{
				Assert.IsTrue(bag.Pop($"second{i}"));
			}

			Assert.AreEqual(0, bag.Count);
		}
	}
}
