using System;
using System.Collections.Generic;

namespace HereticalSolutions.Networking
{
	public interface ITransportAdapter
	{
		bool IsRunning { get; }

		IReadOnlyList<ITransportConnection> Connections { get; }

		void StartHost(int port, int maxConnections);

		void StartClient(string address, int port);

		void Stop();

		void Poll();

		bool TryDequeueEvent(out ITransportEvent transportEvent);

		void Send(int connectionId, ReadOnlySpan<byte> payload, EDeliveryIntent intent);

		void Broadcast(ReadOnlySpan<byte> payload, EDeliveryIntent intent);
	}
}
