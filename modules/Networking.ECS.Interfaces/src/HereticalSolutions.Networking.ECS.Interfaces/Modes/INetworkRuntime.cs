namespace HereticalSolutions.Networking.ECS.Modes
{
    /// <summary>
    /// Top-level runtime facade for one operating mode.
    /// Owns the peer(s), the clock, and the replication/prediction drivers.
    /// </summary>
    public interface INetworkRuntime
    {
        ENetworkMode Mode { get; }
        bool IsServer { get; }
        bool IsClient { get; }
        bool IsHost { get; }

        /// <summary>The network clock driving sim/net ticks.</summary>
        Time.INetworkClock Clock { get; }

        void Start();
        void Stop();

        /// <summary>Advance the runtime by a real-time delta. Called once per frame.</summary>
        void Pump(float deltaTime);
    }
}
