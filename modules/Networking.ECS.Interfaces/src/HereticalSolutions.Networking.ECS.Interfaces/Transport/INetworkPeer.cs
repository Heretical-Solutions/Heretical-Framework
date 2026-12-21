using System;
using System.Collections.Generic;
using System.Net;

namespace HereticalSolutions.Networking.ECS.Transport
{
    public readonly struct NetEvent
    {
        public readonly ENetEventKind Kind;
        public readonly int ConnectionId;
        public readonly IRawPacket Packet;
        public readonly IPEndPoint UnconnectedEndpoint;
        public readonly DisconnectReason DisconnectReason;
        public readonly int Latency;

        public NetEvent(ENetEventKind kind, int connectionId = -1, IRawPacket packet = null,
            IPEndPoint unconnectedEndpoint = null, DisconnectReason disconnectReason = DisconnectReason.Unknown, int latency = 0)
        {
            Kind = kind;
            ConnectionId = connectionId;
            Packet = packet;
            UnconnectedEndpoint = unconnectedEndpoint;
            DisconnectReason = disconnectReason;
            Latency = latency;
        }
    }

    public interface INetEventListener
    {
        bool TryDequeue(out NetEvent ev);
    }

    public interface INetworkPeer : IDisposable
    {
        EPeerStatus Status { get; }

        void StartHost(int port, int maxConnections);
        
        void Stop();

        IReadOnlyList<IConnection> Connections { get; }

        bool TryGetConnection(int connectionId, out IConnection connection);

        void Send(IConnection connection, ReadOnlySpan<byte> payload, EChannel channel, EDeliveryIntent intent);

        void Broadcast(ReadOnlySpan<byte> payload, EChannel channel, EDeliveryIntent intent);

        void SendUnconnected(IPEndPoint to, ReadOnlySpan<byte> payload);

        void Poll();

        INetEventListener Events { get; }
    }
}
