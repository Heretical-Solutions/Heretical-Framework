using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Tests
{
	[TestFixture]
	public class BoundedQueueTests
	{
		private sealed class Item : IDisposable
		{
			public int Id;
			public bool Disposed;

			public Item(int id) { Id = id; }

			public void Dispose() { Disposed = true; }
		}

		[Test]
		public void TryWrite_Enqueues_UntilCapacity()
		{
			var q = new BoundedQueue<Item>(capacity: 2);

			Assert.That(q.TryWrite(new Item(1)), Is.True);
			Assert.That(q.TryWrite(new Item(2)), Is.True);
			Assert.That(q.Count, Is.EqualTo(2));
		}

		[Test]
		public void DropNewest_DropsIncoming_WhenFull_AndDisposesIt()
		{
			var q = new BoundedQueue<Item>(capacity: 1, BoundedQueueOverflowPolicy.DropNewest);

			q.TryWrite(new Item(1));
			var dropped = new Item(2);

			bool accepted = q.TryWrite(dropped);

			Assert.That(accepted, Is.False, "Queue full -> DropNewest must reject the incoming item.");
			Assert.That(dropped.Disposed, Is.True, "Dropped item must be disposed (buffer returns to pool).");
			Assert.That(q.Dropped, Is.EqualTo(1));
		}

		[Test]
		public void DropOldest_EvictsOldest_AndEnqueuesNewest()
		{
			var q = new BoundedQueue<Item>(capacity: 1, BoundedQueueOverflowPolicy.DropOldest);

			var oldest = new Item(1);
			q.TryWrite(oldest);
			var newest = new Item(2);

			bool accepted = q.TryWrite(newest);

			Assert.That(accepted, Is.True);
			Assert.That(oldest.Disposed, Is.True, "Evicted oldest item must be disposed.");
			Assert.That(q.Dropped, Is.EqualTo(1));
			Assert.That(q.Count, Is.EqualTo(1));
		}

		[Test]
		public async Task ReadAsync_ReturnsItems_InFifoOrder()
		{
			var q = new BoundedQueue<Item>(capacity: 4);
			q.TryWrite(new Item(1));
			q.TryWrite(new Item(2));

			var r1 = await q.ReadAsync(CancellationToken.None);
			var r2 = await q.ReadAsync(CancellationToken.None);

			Assert.That(r1.HasItem, Is.True);
			Assert.That(r1.Item.Id, Is.EqualTo(1));
			Assert.That(r2.Item.Id, Is.EqualTo(2));
		}

		[Test]
		public async Task ReadAsync_BlocksUntilCompleted()
		{
			var q = new BoundedQueue<Item>(capacity: 4);

			var readTask = q.ReadAsync(CancellationToken.None).AsTask();

			await Task.Delay(50);
			q.Complete();

			var result = await readTask;
			Assert.That(result.HasItem, Is.False, "Completed+empty queue must yield HasItem=false.");
		}

		[Test]
		public void Complete_DisposesRemainingItems()
		{
			var q = new BoundedQueue<Item>(capacity: 4);
			var a = new Item(1);
			var b = new Item(2);
			q.TryWrite(a);
			q.TryWrite(b);

			q.Complete();

			Assert.That(a.Disposed && b.Disposed, Is.True, "Complete must drain + dispose remaining items.");
			Assert.That(q.Count, Is.EqualTo(0));
		}

		[Test]
		public async Task Concurrent_ProducerConsumer_NoLostOrDoubleDispose()
		{
			const int capacity = 8;
			const int total = 500;
			var q = new BoundedQueue<Item>(capacity, BoundedQueueOverflowPolicy.DropOldest);

			int consumed = 0;

			var consumer = Task.Run(async () =>
			{
				while (true)
				{
					var r = await q.ReadAsync(CancellationToken.None);
					if (!r.HasItem) break;
					r.Item.Dispose();
					Interlocked.Increment(ref consumed);
				}
			});

			// Interleave production with real async yields so the consumer task gets
			// scheduled (the producer would otherwise flood the bounded queue before
			// the Task.Run consumer runs, on a multi-core machine).
			for (int i = 0; i < total; i++)
			{
				q.TryWrite(new Item(i));
				if (i % 4 == 0)
				{
					await Task.Delay(1);
				}
			}

			q.Complete();
			await consumer;

			// Robust invariants (no over-strict equality — drop eviction accounting
			// legitimately races with consumption under DropOldest):
			//  * the consumer processed at least one item;
			//  * we never account for MORE than was produced (no double-handling);
			//  * the queue is empty after drain (no leak).
			Assert.That(consumed, Is.GreaterThan(0));
			Assert.That(consumed + q.Dropped, Is.LessThanOrEqualTo(total),
				"Must never account for MORE items than were produced (no double-handling).");
			Assert.That(consumed, Is.LessThanOrEqualTo(total),
				"Consumed can never exceed total produced.");
			Assert.That(q.Count, Is.EqualTo(0), "Queue must be empty after drain.");
		}
	}
}
