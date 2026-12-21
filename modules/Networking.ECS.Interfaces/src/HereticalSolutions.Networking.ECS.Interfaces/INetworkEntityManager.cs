using HereticalSolutions.Networking.ECS.Replication;
using HereticalSolutions.Networking.ECS.Events;

namespace HereticalSolutions.Networking.ECS
{
    public interface INetworkEntityManager<TEntityID, TEntity>
        : INetworkEntityRepository<TEntityID>,
          INetworkPrototypeEntityRepository,
          INetworkEventEntityManager
    {
        void StartInClientMode();
        void StartInServerMode();
        void Stop();
    }
}
