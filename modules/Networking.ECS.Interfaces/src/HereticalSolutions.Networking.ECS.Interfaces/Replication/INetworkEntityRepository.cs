using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.Replication
{
    public interface INetworkEntityRepository<TEntityID>
    {
        bool TryAllocateNetworkEntityID(
            out NetEntityID networkID);

        bool HasNetworkEntity(NetEntityID networkID);
        bool TryAddNetworkEntity(NetEntityID networkID, TEntityID entityID);
        bool TryRemoveNetworkEntity(NetEntityID networkID);
        bool TryGetEntityID(NetEntityID networkID, out TEntityID entityID);
        bool TryGetNetworkID(TEntityID entityID, out NetEntityID networkID);
    }
}
