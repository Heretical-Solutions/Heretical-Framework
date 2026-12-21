using System;

namespace HereticalSolutions.Networking.ECS.GameState
{
    public interface IDirtyTracker
    {
        void MarkDirty(
            object entity, 
            ushort compTypeId, 
            uint netTick);

        void MarkDeleted(
            NetEntityID netId, 
            uint netTick);
        
        void MarkAllDirty(
            uint netTick);

        DirtyView GetSince(
            uint sinceTick);

        void AdvanceTick();

        int RingSize { get; }
    }
}
