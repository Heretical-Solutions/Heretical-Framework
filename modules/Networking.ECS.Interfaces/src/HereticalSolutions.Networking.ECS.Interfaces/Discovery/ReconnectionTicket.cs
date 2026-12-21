using System;
using System.Net;

namespace HereticalSolutions.Networking.ECS.Discovery
{
    /// <summary>
    /// Ticket for reconnecting to per-session servers (PlayFab, GameLift, etc.).
    /// Contains the address, instance identity, and shared secret needed for the reachability probe.
    /// </summary>
    public struct ReconnectionTicket
    {
        public IPEndPoint Endpoint;
        public Guid InstanceId;
        public byte[] Secret;
        public DateTimeOffset IssuedAt;
        public TimeSpan ValidFor;

        public bool IsValid => DateTimeOffset.UtcNow < IssuedAt + ValidFor;
    }

    public enum EProbeResult : byte
    {
        Reachable,
        NotReachable,
        Rejected,
        InstanceMismatch,
    }
}
