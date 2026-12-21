using System.Collections.Generic;
using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.PVS
{
    public interface IPotentiallyVisibleSet
    {
        string Name { get; }
        void BeginTick(object world, uint netTick);
        void GatherVisible(object session, ICollection<NetEntityID> into);
        void EndTick();
        void AddOverride(int sessionId, NetEntityID entity);
        void RemoveOverride(int sessionId, NetEntityID entity);
        void AddGlobalOverride(NetEntityID entity);
        void RemoveGlobalOverride(NetEntityID entity);
    }
}
