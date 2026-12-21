using System.Collections.Generic;

namespace HereticalSolutions.Networking.ECS.GameState
{
    /// <summary>
    /// Packed game state ready for transmission.
    /// </summary>
    public class GameStatePacket
    {
        public uint FromTick;
        public uint ToTick;
        public uint LastInputAck;
        public List<EntityState> CreatedEntities = new List<EntityState>();
        public List<EntityState> UpdatedEntities = new List<EntityState>();
        public List<NetEntityID> DeletedEntities = new List<NetEntityID>();
    }
}