using System.Collections.Generic;

namespace HereticalSolutions.Networking.ECS.GameState
{
    public struct DirtyTickEntry
    {
        public uint Tick;
        public List<object> DirtyEntities;
        public List<ushort> DirtyCompIds;
        public List<NetEntityID> DeletedEntities;
    }

    public struct DirtyView
    {
        public List<DirtyEntityRecord> Entities;
        public List<NetEntityID> Deletions;
    }

    public struct DirtyEntityRecord
    {
        public object Entity;
        public List<ushort> DirtyCompTypeIds;
    }
}