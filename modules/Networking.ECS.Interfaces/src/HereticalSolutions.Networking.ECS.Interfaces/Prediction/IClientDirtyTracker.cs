using System.Collections.Generic;

namespace HereticalSolutions.Networking.ECS.Prediction
{
    /// <summary>
    /// Tracks which entities and components were modified during client-side prediction.
    /// Used by the reconciler to know what to reset when server state arrives.
    /// </summary>
    public interface IClientDirtyTracker
    {
        bool PredictionNeedsResetting { get; }
        IEnumerable<object> DirtyEntities { get; }
        IEnumerable<object> PredictedSpawnEntities { get; }
        void MarkDirty(object entity);
        void MarkComponentRemoved(object entity, ushort compTypeId);
        void MarkComponentAdded(object entity, ushort compTypeId);
        void MarkPredictedSpawn(object entity);
        IEnumerable<ushort> GetComponents(object entity);
        IEnumerable<ushort> GetAddedComponents(object entity);
        IEnumerable<ushort> GetRemovedComponents(object entity);
        void Reset();
    }
}
