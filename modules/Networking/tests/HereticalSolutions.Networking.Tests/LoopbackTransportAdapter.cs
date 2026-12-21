using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace HereticalSolutions.Networking.Tests
{
	public class LoopbackTransportAdapter : ITransportAdapter
	{
		private readonly ConcurrentQueue<LoopbackTransportEvent> incomingQueue;

		private readonly ConcurrentBag<LoopbackTransportEvent> eventPool;

		private readonly List<ITransportConnection> connections;

		private bool isRunning;

		public IReadOnlyList<ITransportConnection> Connections
		{
			get
			{
				lock (connections)
				{
					return connections.AsReadOnly();
				}
			}
		}

		public bool IsRunning => isRunning;

		public LoopbackTransportAdapter Partner { get; set; }

		public LoopbackTransportAdapter()
		{
			incomingQueue = new ConcurrentQueue<LoopbackTransportEvent>();

			eventPool = new ConcurrentBag<LoopbackTransportEvent>();

			connections = new List<ITransportConnection>();

			for (int i = 0; i < 32; i++)
			{
				eventPool.Add(new LoopbackTransportEvent());
			}

			isRunning = false;
		}

		public void StartHost(int port, int maxConnections)
		{
			isRunning = true;

			connections.Add(new LoopbackTransportConnection(1, "host"));
		}

		public void StartClient(string address, int port)
		{
			isRunning = true;

			connections.Add(new LoopbackTransportConnection(1, "client@" + address + ":" + port));

			Partner?.InjectEvent(
				ETransportEventKind.Connected,
				1,
				null,
				null,
				0);
		}

		public void Stop()
		{
			isRunning = false;

			connections.Clear();
		}

		public void Poll()
		{
		}

		public bool TryDequeueEvent(out ITransportEvent transportEvent)
		{
			if (incomingQueue.TryDequeue(out var evt))
			{
				transportEvent = evt;

				return true;
			}

			transportEvent = null;

			return false;
		}

		public void Send(int connectionId, ReadOnlySpan<byte> payload, EDeliveryIntent intent)
		{
			if (Partner != null)
			{
				var data = new byte[payload.Length];

				payload.CopyTo(data);

				Partner.InjectEvent(
					ETransportEventKind.Packet,
					connectionId,
					data,
					null,
					0);
			}
		}

		public void Broadcast(ReadOnlySpan<byte> payload, EDeliveryIntent intent)
		{
			if (Partner != null)
			{
				var data = new byte[payload.Length];

				payload.CopyTo(data);

				Partner.InjectEvent(
					ETransportEventKind.Packet,
					1,
					data,
					null,
					0);
			}
		}

		public void InjectEvent(
			ETransportEventKind kind,
			int connectionId,
			byte[] payload,
			string disconnectReason,
			int latency)
		{
			var evt = Rent();
			evt.Kind = kind;
			evt.ConnectionId = connectionId;
			evt.Payload = payload != null ? new ReadOnlyMemory<byte>(payload) : ReadOnlyMemory<byte>.Empty;
			evt.DisconnectReason = disconnectReason;
			evt.Latency = latency;

			incomingQueue.Enqueue(evt);
		}

		private LoopbackTransportEvent Rent()
		{
			if (eventPool.TryTake(out var evt))
			{
				return evt;
			}

			return new LoopbackTransportEvent();
		}
	}

	public class LoopbackTransportEvent : ITransportEvent
	{
		public ETransportEventKind Kind { get; set; }
		public int ConnectionId { get; set; }
		public ReadOnlyMemory<byte> Payload { get; set; }
		public string DisconnectReason { get; set; }
		public int Latency { get; set; }
	}

	public class LoopbackTransportConnection : ITransportConnection
	{
		public int ConnectionId { get; }
		public string RemoteEndPoint { get; }
		public int Latency => 0;

		public LoopbackTransportConnection(int connectionId, string endpoint)
		{
			ConnectionId = connectionId;
			RemoteEndPoint = endpoint;
		}
	}
}
