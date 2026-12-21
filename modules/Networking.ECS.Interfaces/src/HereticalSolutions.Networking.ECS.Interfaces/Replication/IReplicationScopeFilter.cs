using HereticalSolutions.Entities;

namespace HereticalSolutions.Networking.ECS.Replication
{
    /// <summary>
    /// Server-side source of truth for whether an entity should be replicated at all.
    /// Reads the entity's scope: only <see cref="EEntityScope.REPLICATED"/>
    /// entities enter the packer/PVS. The default implementation reads a scope component;
    /// games may override to map scope from another store.
    /// </summary>
    public interface IReplicationScopeFilter
    {
        /// <summary>True when the entity is in the replicated scope and should be tracked/sent.</summary>
        bool IsReplicated(EntityRef entityRef);
    }
}
