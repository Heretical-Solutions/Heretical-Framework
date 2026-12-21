using System.Collections.Concurrent;

namespace HereticalSolutions.Networking.LiteNetLib
{
	public class LiteNetLibTransportEventQueue
	{
		private readonly ConcurrentQueue<LiteNetLibTransportEvent> eventQueue;

		private readonly ConcurrentBag<LiteNetLibTransportEvent> pool;

		public LiteNetLibTransportEventQueue()
		{
			eventQueue = new ConcurrentQueue<LiteNetLibTransportEvent>();

			pool = new ConcurrentBag<LiteNetLibTransportEvent>();

			for (int i = 0; i < 64; i++)
			{
				pool.Add(new LiteNetLibTransportEvent());
			}
		}

		public void EnqueueConnected(int connectionId)
		{
			var evt = Rent();
			evt.SetConnected(connectionId);
			eventQueue.Enqueue(evt);
		}

		public void EnqueueDisconnected(int connectionId, string reason)
		{
			var evt = Rent();
			evt.SetDisconnected(connectionId, reason);
			eventQueue.Enqueue(evt);
		}

		public void EnqueuePacket(int connectionId, byte[] payload)
		{
			var evt = Rent();
			evt.SetPacket(connectionId, payload);
			eventQueue.Enqueue(evt);
		}

		public void EnqueueLatencyUpdated(int connectionId, int latency)
		{
			var evt = Rent();
			evt.SetLatencyUpdated(connectionId, latency);
			eventQueue.Enqueue(evt);
		}

		public void EnqueueError(int connectionId)
		{
			var evt = Rent();
			evt.SetError(connectionId);
			eventQueue.Enqueue(evt);
		}

		public bool TryDequeue(out ITransportEvent transportEvent)
		{
			if (eventQueue.TryDequeue(out var evt))
			{
				transportEvent = evt;

				return true;
			}

			transportEvent = null;

			return false;
		}

		public void Return(LiteNetLibTransportEvent evt)
		{
			evt.Reset();

			pool.Add(evt);
		}

		private LiteNetLibTransportEvent Rent()
		{
			if (pool.TryTake(out var evt))
			{
				return evt;
			}

			return new LiteNetLibTransportEvent();
		}
	}
}
