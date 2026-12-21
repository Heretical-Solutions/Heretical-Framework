namespace HereticalSolutions.Networking.ECS.Modes
{
    /// <summary>
    /// Mode-aware context for game systems that need to know the runtime topology.
    /// Inject this instead of scattering mode checks through gameplay code.
    /// </summary>
    public interface IModeContext
    {
        bool IsServer { get; }
        bool IsClient { get; }
        bool IsHost { get; }
        bool IsLocalOnly { get; }
    }

    /// <summary>Default <see cref="IModeContext"/> derived from an <see cref="INetworkRuntime"/>.</summary>
    public sealed class ModeContext : IModeContext
    {
        public bool IsServer { get; }
        public bool IsClient { get; }
        public bool IsHost { get; }
        public bool IsLocalOnly { get; }

        public ModeContext(INetworkRuntime runtime)
        {
            IsServer = runtime.IsServer;
            IsClient = runtime.IsClient;
            IsHost = runtime.IsHost;
            IsLocalOnly = runtime.Mode == ENetworkMode.Local;
        }
    }
}
