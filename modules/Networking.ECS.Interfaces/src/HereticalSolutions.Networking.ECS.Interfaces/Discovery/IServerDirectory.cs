using System;
using System.Collections.Generic;
using System.Threading;

namespace HereticalSolutions.Networking.ECS.Discovery
{
    /// <summary>
    /// Abstracts server discovery from multiple sources (direct, LAN, master server).
    /// Implementations may be composed via a composite directory.
    /// </summary>
    public interface IServerDirectory
    {
        /// <summary>
        /// Lists all currently discoverable servers.
        /// May block for a short time to collect responses (LAN broadcast).
        /// </summary>
        IReadOnlyList<ServerListEntry> List(CancellationToken ct = default);

        /// <summary>
        /// Starts background discovery. Results are published via callback.
        /// </summary>
        void StartDiscovery(Action<ServerListEntry> onServerFound, int intervalMs = 2000, CancellationToken ct = default);

        /// <summary>
        /// Stops background discovery.
        /// </summary>
        void StopDiscovery();
    }
}
