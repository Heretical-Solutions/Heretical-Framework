using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.GameState
{
    public struct EntityState
    {
        public NetEntityID NetId;
        public bool IsCreate;
        public ComponentChange[] Components;
        public ushort[] RemovedComponents;
    }

    public struct ComponentChange
    {
        public ushort CompTypeId;
        public byte Flags;
        public byte PayloadKind;
        public byte[] Payload;
    }

    public struct GameState
    {
        public uint FromTick;
        public uint ToTick;
        public uint LastInputAck;
        public EntityState[] CreatedEntities;
        public EntityState[] UpdatedEntities;
        public NetEntityID[] DeletedEntities;
    }
}
