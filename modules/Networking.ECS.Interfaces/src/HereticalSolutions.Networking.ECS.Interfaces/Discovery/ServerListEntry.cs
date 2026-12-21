using System;
using System.Net;

namespace HereticalSolutions.Networking.ECS.Discovery
{
    /// <summary>
    /// Represents a discovered server entry from any discovery source (direct, LAN, master).
    /// </summary>
    public struct ServerListEntry
    {
        public string Name;
        public IPEndPoint Endpoint;
        public int Players;
        public int MaxPlayers;
        public string GameMode;
        public ushort Ping;
        public string[] Tags;
        public Guid InstanceId;
        public EDiscoverySource Source;

        public override string ToString() => $"{Name} ({Endpoint}) [{Source}]";
    }

    public enum EDiscoverySource : byte
    {
        Direct,
        LanBroadcast,
        MasterServer,
    }
}
