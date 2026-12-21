using System;

namespace HereticalSolutions.Networking
{
	public interface ITransportEvent
	{
		ETransportEventKind Kind { get; }

		int ConnectionId { get; }

		ReadOnlyMemory<byte> Payload { get; }

		string DisconnectReason { get; }

		int Latency { get; }
	}
}
