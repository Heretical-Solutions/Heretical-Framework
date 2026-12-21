namespace HereticalSolutions.Networking.ECS.Replication
{
    /// <summary>
    /// Server-side replication driver. Consumes dirty tracking + PVS and emits
    /// per-session snapshots on the net-tick. Owns the NetEntityID space.
    /// </summary>
    public interface IReplicationServer
    {
        /// <summary>Register a freshly spawned replicated entity. Allocates a NetEntityID.</summary>
        bool TryTrackEntity(HereticalSolutions.Entities.EntityRef entityRef, out GameState.NetEntityID netId);

        /// <summary>Stop tracking an entity (records a deletion for connected sessions).</summary>
        bool TryUntrackEntity(HereticalSolutions.Entities.EntityRef entityRef);

        /// <summary>Called when a session completes its handshake and is ready for snapshots.</summary>
        void OnSessionReady(Session session);

        /// <summary>Called when a session ends.</summary>
        void OnSessionRemoved(int sessionId);

        /// <summary>Build and send snapshots for all ready sessions. Called once per net-tick.</summary>
        void SendGameStates(uint fromTick, uint toTick);

        /// <summary>Mark an entity's component dirty for the next snapshot.</summary>
        void MarkDirty(GameState.NetEntityID netId, ushort compTypeId, uint netTick);

        /// <summary>The entity id translation table.</summary>
        GameState.INetEntityRefMap EntityMap { get; }
    }

    /// <summary>
    /// Client-side replication driver. Buffers incoming snapshots, applies them to the
    /// local world, and acks them back to the server.
    /// </summary>
    public interface IReplicationClient
    {
        /// <summary>Enqueue a raw snapshot packet for processing.</summary>
        void OnGameStateReceived(GameState.GameState state);

        /// <summary>Process all pending snapshots in order. Called once per sim-tick boundary.</summary>
        void ApplyPendingStates();

        /// <summary>The client-side NetEntityID ↔ EntityRef table.</summary>
        GameState.INetEntityRefMap EntityMap { get; }

        /// <summary>Last server tick we have fully applied.</summary>
        uint LastAppliedTick { get; }
    }
}
