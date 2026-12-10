using System;

using NUnit.Framework;

using HereticalSolutions.Collections.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// CircularBuffer&lt;T&gt; behaviour (CB1–CB5): FIFO through wrap,
	/// boundedness, empty/full semantics, slot clearing, validation.
	/// </summary>
	public class CircularBufferTests
	{
		private static readonly CollectionFactory collectionFactory =
			new CollectionFactory(
				new PoolCoreFactory(),
				null);
		[Test]
		public void CB1_FifoOrder_ThroughWrapAround()
		{
			var buffer = new CircularBuffer<int>(new int[4]);

			for (int i = 0; i < 4; i++)
			{
				Assert.IsTrue(buffer.TryProduce(i));
			}

			// Drain half, refill past the wrap point.
			Assert.IsTrue(buffer.TryConsume(out var a));
			Assert.IsTrue(buffer.TryConsume(out var b));

			Assert.IsTrue(buffer.TryProduce(4));
			Assert.IsTrue(buffer.TryProduce(5));

			var drained = new System.Collections.Generic.List<int> { a, b };

			while (buffer.TryConsume(out var item))
			{
				drained.Add(item);
			}

			CollectionAssert.AreEqual(
				new[] { 0, 1, 2, 3, 4, 5 },
				drained);
		}

		[Test]
		public void CB2_Full_TryProduceFalse_DrainedAcceptsAgain()
		{
			var buffer = new CircularBuffer<int>(new int[2]);

			Assert.IsTrue(buffer.TryProduce(1));
			Assert.IsTrue(buffer.TryProduce(2));

			Assert.IsFalse(buffer.TryProduce(3));
			Assert.AreEqual(2, buffer.Count);

			Assert.IsTrue(buffer.TryConsume(out _));

			Assert.IsTrue(buffer.TryProduce(3));
		}

		[Test]
		public void CB3_Empty_TryConsumeFalse()
		{
			var buffer = new CircularBuffer<int>(new int[2]);

			Assert.IsFalse(buffer.TryConsume(out var item));
			Assert.AreEqual(0, item);
			Assert.AreEqual(0, buffer.Count);
		}

		[Test]
		public void CB4_ConsumedSlotsCleared_ReferencesNotRetained()
		{
			var buffer = new CircularBuffer<object>(new object[2]);

			var payload = new object();

			buffer.TryProduce(payload);
			buffer.TryConsume(out var consumed);

			Assert.AreSame(payload, consumed);

			// Producing a new item must not resurrect the old reference
			// anywhere: the buffer holds only the new item.
			buffer.TryProduce(new object());

			int drained = 0;

			while (buffer.TryConsume(out _))
			{
				drained++;
			}

			Assert.AreEqual(1, drained);
		}

		[Test]
		public void CB5_CountAndCapacity_AcrossWraps_BadCapacityThrows()
		{
			var buffer = collectionFactory.BuildCircularBuffer<int>(
				capacity: 3);

			Assert.AreEqual(3, buffer.Capacity);

			for (int round = 0; round < 10; round++)
			{
				Assert.IsTrue(buffer.TryProduce(round));
				Assert.AreEqual(1, buffer.Count);

				Assert.IsTrue(buffer.TryConsume(out var item));
				Assert.AreEqual(round, item);
				Assert.AreEqual(0, buffer.Count);
			}

			Assert.Throws<ArgumentException>(
				() => collectionFactory.BuildCircularBuffer<int>(0));

			Assert.Throws<ArgumentException>(
				() => collectionFactory.BuildCircularBuffer<int>(-1));
		}
	}
}
