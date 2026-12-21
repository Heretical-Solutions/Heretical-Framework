using System;
using System.Threading;

namespace HereticalSolutions.Networking.ECS.Discovery
{
    /// <summary>
    /// Probes whether a server is still reachable using the reconnection ticket.
    /// Used for per-session servers (PlayFab, GameLift) where the client may need
    /// to send packets to a server that has not yet seen this client.
    /// </summary>
    public interface IServerReachabilityProber
    {
        EProbeResult Probe(ReconnectionTicket ticket, int timeoutMs = 3000, CancellationToken ct = default);
    }
}
