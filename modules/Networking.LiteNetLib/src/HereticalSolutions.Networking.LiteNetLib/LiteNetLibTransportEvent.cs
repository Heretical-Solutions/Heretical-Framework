using System;

namespace HereticalSolutions.Networking.LiteNetLib
{
	public class LiteNetLibTransportEvent : ITransportEvent
	{
		public ETransportEventKind Kind { get; set; }

		public int ConnectionId { get; set; }

		public ReadOnlyMemory<byte> Payload { get; set; }

		public string DisconnectReason { get; set; }

		public int Latency { get; set; }

		public void SetConnected(int connectionId)
		{
			Kind = ETransportEventKind.Connected;
			ConnectionId = connectionId;
			Payload = ReadOnlyMemory<byte>.Empty;
			DisconnectReason = null;
			Latency = 0;
		}

		public void SetDisconnected(int connectionId, string reason)
		{
			Kind = ETransportEventKind.Disconnected;
			ConnectionId = connectionId;
			Payload = ReadOnlyMemory<byte>.Empty;
			DisconnectReason = reason;
			Latency = 0;
		}

		public void SetPacket(int connectionId, byte[] payload)
		{
			Kind = ETransportEventKind.Packet;
			ConnectionId = connectionId;
			Payload = new ReadOnlyMemory<byte>(payload);
			DisconnectReason = null;
			Latency = 0;
		}

		public void SetLatencyUpdated(int connectionId, int latency)
		{
			Kind = ETransportEventKind.LatencyUpdated;
			ConnectionId = connectionId;
			Payload = ReadOnlyMemory<byte>.Empty;
			DisconnectReason = null;
			Latency = latency;
		}

		public void SetError(int connectionId)
		{
			Kind = ETransportEventKind.Error;
			ConnectionId = connectionId;
			Payload = ReadOnlyMemory<byte>.Empty;
			DisconnectReason = null;
			Latency = 0;
		}

		public void Reset()
		{
			Kind = ETransportEventKind.Error;
			ConnectionId = -1;
			Payload = ReadOnlyMemory<byte>.Empty;
			DisconnectReason = null;
			Latency = 0;
		}
	}
}
