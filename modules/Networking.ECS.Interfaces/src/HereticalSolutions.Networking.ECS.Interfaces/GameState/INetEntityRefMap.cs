using HereticalSolutions.Entities;

namespace HereticalSolutions.Networking.ECS.GameState
{
    /// <summary>
    /// Bidirectional translation between network identity (<see cref="NetEntityID"/>)
    /// and the framework's canonical entity identity (<see cref="EntityRef"/>).
    ///
    /// <para>Server side: allocates new <see cref="NetEntityID"/> values for spawned
    /// replicated entities and records the mapping.</para>
    ///
    /// <para>Client side: the mapping is populated as entity creations arrive in
    /// snapshots; predicted-spawn entities use the reserved range
    /// <c>NetEntityIdRanges.PredictedRangeMin..PredictedRangeMax</c> until reconciled.</para>
    /// </summary>
    public interface INetEntityRefMap
    {
        /// <summary>Server: allocate a fresh network id. Returns false when exhausted.</summary>
        bool TryAllocate(out NetEntityID netId);

        /// <summary>Record (or overwrite) a mapping. Returns false on invalid input.</summary>
        bool Register(NetEntityID netId, EntityRef entityRef);

        bool TryGetRef(NetEntityID netId, out EntityRef entityRef);
        bool TryGetNetId(EntityRef entityRef, out NetEntityID netId);

        bool HasNetId(NetEntityID netId);
        bool HasRef(EntityRef entityRef);

        bool Remove(NetEntityID netId);

        /// <summary>All currently mapped network ids. Allocation-free enumeration not guaranteed.</summary>
        System.Collections.Generic.IEnumerable<NetEntityID> AllNetIds { get; }

        int Count { get; }
        void Clear();
    }

    /// <summary>
    /// Constants for <see cref="NetEntityID"/> allocation ranges.
    /// </summary>
    public static class NetEntityIdRanges
    {
        /// <summary>First usable server-allocated id (0 = invalid sentinel).</summary>
        public const ushort ServerRangeMin = 1;

        /// <summary>First id in the client-predicted reserved range.</summary>
        public const ushort PredictedRangeMin = 0xFC00;

        /// <summary>Last id in the client-predicted reserved range.</summary>
        public const ushort PredictedRangeMax = 0xFFFE;
    }
}
