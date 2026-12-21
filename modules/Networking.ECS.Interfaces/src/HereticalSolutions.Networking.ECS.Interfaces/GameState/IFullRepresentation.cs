using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.GameState
{
    /// <summary>
    /// Holds the most recent authoritative server payload for every known
    /// (NetEntityId, compTypeId) pair. Used by the reconciler to reset
    /// predicted entities to their last known server state, fill in implicit
    /// data for delta snapshots, and construct full states for debugging.
    /// </summary>
    public interface IFullRepresentation
    {
        /// <summary>Retrieves the last serialized payload for a component, or false if unknown.</summary>
        bool TryGetLast(NetEntityID id, ushort compTypeId, out byte[] payload);

        /// <summary>Whether the server has a record of this component on this entity.</summary>
        bool HasComponent(NetEntityID id, ushort compTypeId);

        /// <summary>Apply an EntityState delta to the full representation.</summary>
        void Update(in EntityState state);

        /// <summary>Forget all state for a NetEntityId (e.g. after deletion).</summary>
        void Remove(NetEntityID id);

        /// <summary>Drop every entry.</summary>
        void Clear();
    }
}
