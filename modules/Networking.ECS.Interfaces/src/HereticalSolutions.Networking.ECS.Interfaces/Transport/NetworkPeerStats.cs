namespace HereticalSolutions.Networking.ECS.Transport
{
    /// <summary>
    /// Diagnostics snapshot for a network peer.
    /// </summary>
    public struct NetworkPeerStats
    {
        public int BytesSentPerSecond;
        public int BytesReceivedPerSecond;
        public int PacketsSentPerSecond;
        public int PacketsReceivedPerSecond;
        public int PacketsDropped;
        public int ConnectionCount;
        public int AveragePing;
    }
}
