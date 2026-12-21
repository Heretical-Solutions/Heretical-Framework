using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteNetLib.Tests
{
	[TestFixture]
	public class LiteNetLibTransportEventQueueTests
	{
		[Test]
		public void TryDequeue_EmptyQueue_ReturnsFalseAndNullEvent()
		{
			var queue = new LiteNetLibTransportEventQueue();

			Assert.That(queue.TryDequeue(out ITransportEvent transportEvent), Is.False);
			Assert.IsNull(transportEvent);
		}

		[Test]
		public void EnqueueDequeue_PreservesFifoOrderAcrossEventKinds()
		{
			var queue = new LiteNetLibTransportEventQueue();

			queue.EnqueueConnected(1);
			queue.EnqueuePacket(2, new byte[] { 9, 8, 7 });
			queue.EnqueueDisconnected(3, "Timeout");
			queue.EnqueueLatencyUpdated(4, 42);
			queue.EnqueueError(5);

			Assert.That(queue.TryDequeue(out ITransportEvent first), Is.True);
			var connected = (LiteNetLibTransportEvent)first;
			Assert.AreEqual(ETransportEventKind.Connected, connected.Kind);
			Assert.AreEqual(1, connected.ConnectionId);

			Assert.That(queue.TryDequeue(out ITransportEvent second), Is.True);
			var packet = (LiteNetLibTransportEvent)second;
			Assert.AreEqual(ETransportEventKind.Packet, packet.Kind);
			Assert.AreEqual(2, packet.ConnectionId);
			Assert.That(packet.Payload.ToArray(), Is.EqualTo(new byte[] { 9, 8, 7 }));

			Assert.That(queue.TryDequeue(out ITransportEvent third), Is.True);
			var disconnected = (LiteNetLibTransportEvent)third;
			Assert.AreEqual(ETransportEventKind.Disconnected, disconnected.Kind);
			Assert.AreEqual(3, disconnected.ConnectionId);
			Assert.AreEqual("Timeout", disconnected.DisconnectReason);

			Assert.That(queue.TryDequeue(out ITransportEvent fourth), Is.True);
			var latency = (LiteNetLibTransportEvent)fourth;
			Assert.AreEqual(ETransportEventKind.LatencyUpdated, latency.Kind);
			Assert.AreEqual(4, latency.ConnectionId);
			Assert.AreEqual(42, latency.Latency);

			Assert.That(queue.TryDequeue(out ITransportEvent fifth), Is.True);
			var error = (LiteNetLibTransportEvent)fifth;
			Assert.AreEqual(ETransportEventKind.Error, error.Kind);
			Assert.AreEqual(5, error.ConnectionId);

			Assert.That(queue.TryDequeue(out _), Is.False);
		}

		[Test]
		public void Return_ResetsTheEventToPooledDefaults()
		{
			var queue = new LiteNetLibTransportEventQueue();

			queue.EnqueueConnected(7);

			Assert.That(queue.TryDequeue(out ITransportEvent dequeued), Is.True);

			var transportEvent = (LiteNetLibTransportEvent)dequeued;
			transportEvent.Kind = ETransportEventKind.Packet;
			transportEvent.ConnectionId = 99;
			transportEvent.Latency = 5;
			transportEvent.DisconnectReason = "stale";

			queue.Return(transportEvent);

			Assert.AreEqual(ETransportEventKind.Error, transportEvent.Kind);
			Assert.AreEqual(-1, transportEvent.ConnectionId);
			Assert.That(transportEvent.Payload.IsEmpty, Is.True);
			Assert.IsNull(transportEvent.DisconnectReason);
			Assert.AreEqual(0, transportEvent.Latency);
		}

		[Test]
		public void Rent_ReusesTheReturnedEventInstance()
		{
			var queue = new LiteNetLibTransportEventQueue();

			queue.EnqueueConnected(1);

			Assert.That(queue.TryDequeue(out ITransportEvent dequeued), Is.True);

			LiteNetLibTransportEvent first = (LiteNetLibTransportEvent)dequeued;
			queue.Return(first);

			queue.EnqueueConnected(2);

			Assert.That(queue.TryDequeue(out ITransportEvent requeued), Is.True);

			Assert.AreSame(first, requeued);
		}

		[Test]
		public void Enqueue_MoreThanThePrewarmedPool_SucceedsInOrder()
		{
			var queue = new LiteNetLibTransportEventQueue();

			const int eventCount = 65;

			for (int i = 0; i < eventCount; i++)
			{
				queue.EnqueueConnected(i);
			}

			for (int i = 0; i < eventCount; i++)
			{
				Assert.That(queue.TryDequeue(out ITransportEvent transportEvent), Is.True);

				var transport = (LiteNetLibTransportEvent)transportEvent;
				Assert.AreEqual(ETransportEventKind.Connected, transport.Kind);
				Assert.AreEqual(i, transport.ConnectionId);
			}

			Assert.That(queue.TryDequeue(out _), Is.False);
		}

		[Test]
		public void ParallelEnqueueParallelDequeue_DeliversEveryEvent()
		{
			var queue = new LiteNetLibTransportEventQueue();

			const int producerCount = 4;
			const int perProducer = 250;
			int total = producerCount * perProducer;

			var producers = new Task[producerCount];
			for (int p = 0; p < producerCount; p++)
			{
				int index = p;
				producers[p] = Task.Run(() =>
				{
					for (int i = 0; i < perProducer; i++)
					{
						queue.EnqueuePacket(index * perProducer + i, new byte[] { (byte)i });
					}
				});
			}

			Task.WaitAll(producers);

			int dequeued = 0;

			var consumers = new Task[producerCount];
			for (int c = 0; c < producerCount; c++)
			{
				consumers[c] = Task.Run(() =>
				{
					bool draining = true;
					while (draining)
					{
						if (queue.TryDequeue(out _))
						{
							Interlocked.Increment(ref dequeued);
						}
						else
						{
							draining = false;
						}
					}
				});
			}

			Task.WaitAll(consumers);

			Assert.AreEqual(total, dequeued);
		}
	}
}