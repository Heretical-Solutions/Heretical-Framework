using HereticalSolutions.Networking.ECS.PVS;

namespace HereticalSolutions.Networking.ECS.GameState
{
    public interface IGameStatePacker
    {
        GameStatePacket Build(
            object session,
            IDirtyTracker dirty,
            IDeletionHistory deletions,
            IPotentiallyVisibleSet pvs,
            uint fromTick,
            uint toTick);
    }

    public interface IGameStateUnpacker
    {
        bool TryUnpack(byte[] data, out GameState gameState);
    }
}
