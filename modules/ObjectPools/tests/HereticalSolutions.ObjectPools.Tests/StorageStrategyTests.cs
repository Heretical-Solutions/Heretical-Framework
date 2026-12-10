using System;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Storage strategy behaviour, per strategy. Includes the PackedArray grow
	/// regression (V1 R1: resize was a no-op that discarded the new array).
	/// </summary>
	public class StorageStrategyTests
	{
		private static int counter;

		private static int Allocate() => ++counter;

		[Test]
		public void Stack_TryTake_Empty_ReturnsFalse()
		{
			var storage = new StackStorage<int>(0);

			Assert.IsFalse(storage.TryTake(out _));
		}

		[Test]
		public void Stack_Grow_ThenTake_ReturnsAllocated()
		{
			counter = 0;

			var storage = new StackStorage<int>(0);

			storage.Grow(3, Allocate);

			Assert.AreEqual(3, storage.AvailableCount);

			Assert.IsTrue(storage.TryTake(out var a));
			Assert.IsTrue(storage.TryTake(out var b));
			Assert.IsTrue(storage.TryTake(out var c));

			// LIFO order.
			Assert.AreEqual(3, a);
			Assert.AreEqual(2, b);
			Assert.AreEqual(1, c);
		}

		[Test]
		public void Queue_Take_IsFIFO()
		{
			counter = 0;

			var storage = new QueueStorage<int>(0);

			storage.Grow(3, Allocate);

			Assert.IsTrue(storage.TryTake(out var a));
			Assert.IsTrue(storage.TryTake(out var b));

			Assert.AreEqual(1, a);
			Assert.AreEqual(2, b);
		}

		[Test]
		public void LinkedList_Add_ThenTake_ReturnsMostRecent()
		{
			var storage = new LinkedListStorage<int>(0);

			storage.Grow(2, Allocate);

			storage.TryTake(out var first);

			storage.Add(100);

			Assert.IsTrue(storage.TryTake(out var taken));

			Assert.AreEqual(100, taken);
		}

		// R1 regression: PackedArray grow must actually grow.
		[Test]
		public void PackedArray_Grow_ActuallyGrows()
		{
			counter = 0;

			var storage = new PackedArrayStorage<int>(2);

			storage.Grow(2, Allocate);

			Assert.AreEqual(4, storage.Capacity);

			// Exhaust it.
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsFalse(storage.TryTake(out _));

			// Grow by 3 — must succeed and assign the new array back.
			storage.Grow(3, Allocate);

			Assert.AreEqual(7, storage.Capacity);

			// Must be able to take the newly grown elements without
			// IndexOutOfRangeException (the V1 bug).
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsTrue(storage.TryTake(out _));
			Assert.IsFalse(storage.TryTake(out _));
		}

		[Test]
		public void PackedArray_Add_KeepsLiveRegionPacked()
		{
			counter = 0;

			var storage = new PackedArrayStorage<int>(0);

			storage.Grow(4, Allocate);

			storage.TryTake(out var a); // 1
			storage.TryTake(out var b); // 2
			storage.TryTake(out var c); // 3

			Assert.AreEqual(3, storage.LiveCount);

			// Return the middle one; live region must stay packed.
			storage.Add(b);

			Assert.AreEqual(2, storage.LiveCount);
			Assert.AreEqual(2, storage.AvailableCount);

			// The returned element must be takeable again.
			Assert.IsTrue(storage.TryTake(out var retaken));
			Assert.AreEqual(2, retaken);
		}

		[Test]
		public void PackedArray_Add_ForeignElement_Throws()
		{
			var storage = new PackedArrayStorage<int>(0);

			storage.Grow(1, Allocate);

			storage.TryTake(out _);

			Assert.Throws<ForeignElementException>(
				() => storage.Add(999));
		}

		[Test]
		public void PackedArray_RemoveAvailable_Truncates()
		{
			counter = 0;

			var storage = new PackedArrayStorage<int>(0);

			storage.Grow(5, Allocate);

			storage.TryTake(out _);
			storage.TryTake(out _);

			int evicted = storage.RemoveAvailable(2, null);

			Assert.AreEqual(2, evicted);
			Assert.AreEqual(3, storage.Capacity);
			Assert.AreEqual(2, storage.LiveCount);
			Assert.AreEqual(1, storage.AvailableCount);
		}

		[Test]
		public void Stack_RemoveAvailable_InvokesOnEvict()
		{
			counter = 0;

			var storage = new StackStorage<int>(0);

			storage.Grow(3, Allocate);

			int evictedCount = 0;

			int evicted = storage.RemoveAvailable(2, _ => evictedCount++);

			Assert.AreEqual(2, evicted);
			Assert.AreEqual(2, evictedCount);
			Assert.AreEqual(1, storage.AvailableCount);
		}
	}
}
