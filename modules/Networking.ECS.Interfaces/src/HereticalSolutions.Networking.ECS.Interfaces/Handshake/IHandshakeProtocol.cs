using System;
using System.Threading;
using HereticalSolutions.Networking.ECS.Transport;

namespace HereticalSolutions.Networking.ECS.Handshake
{
    /// <summary>
    /// Pluggable handshake protocol for connection establishment.
    /// Different game modes can use different protocols (MMO direct, MOBA lobby, etc.).
    /// </summary>
    public interface IHandshakeProtocol
    {
        string Name { get; }

        /// <summary>
        /// Server-side handshake execution.
        /// </summary>
        EHandshakeOutcome RunServer(IConnection connection, IHandshakeIO io, CancellationToken ct = default);

        /// <summary>
        /// Client-side handshake execution.
        /// </summary>
        EHandshakeOutcome RunClient(IConnection connection, IHandshakeIO io, CancellationToken ct = default);
    }

    /// <summary>
    /// I/O abstraction for handshake protocols.
    /// Allows protocols to send and receive handshake packets without knowing the transport.
    /// </summary>
    public interface IHandshakeIO
    {
        void Send<T>(in T packet) where T : struct, IHandshakePacket;
        bool TryReceive<T>(out T packet, int timeoutMs = 3000) where T : struct, IHandshakePacket;
    }

    /// <summary>
    /// Marker interface for handshake packets.
    /// All handshake packets must be structs to avoid allocations.
    /// </summary>
    public interface IHandshakePacket { }
}
