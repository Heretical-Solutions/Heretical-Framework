using System.Collections.Generic;

namespace HereticalSolutions.Networking.ECS.GameState
{
    public interface IAckTracker
    {
        uint OldestAckedTick { get; }
        void OnAck(int sessionId, uint ackedTick);
        void OnSessionRemoved(int sessionId);
        uint GetAckedTick(int sessionId);
    }

    public interface IDeletionHistory
    {
        void Record(NetEntityID netId, uint deletedAtTick);
        IEnumerable<NetEntityID> GetDeletedSince(uint sinceTick);
        void Cull(uint upToTick);
    }
}
