using System.Collections.Generic;
using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.PVS
{
    /// <summary>
    /// Pluggable chunking strategy for ChunkedPVS.
    /// Implementations can use uniform grid, spatial hashing, octrees, etc.
    /// </summary>
    public interface IPVSChunkProvider
    {
        void OnEntityMoved(object entity, NetEntityID netId, in PvsVector3 worldPos);
        void OnEntityRemoved(NetEntityID netId);
        void Query(in PvsViewBounds bounds, ICollection<NetEntityID> into);
        void OnTickBegin();
        void OnTickEnd();
    }

    /// <summary>
    /// Simple 3D vector for PVS calculations.
    /// Engine-agnostic alternative to UnityEngine.Vector3.
    /// </summary>
    public struct PvsVector3
    {
        public float X, Y, Z;
        public PvsVector3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    /// <summary>
    /// View bounds for PVS queries.
    /// </summary>
    public struct PvsViewBounds
    {
        public PvsVector3 Center;
        public float PriorityRange;
        public float MaxRange;
        public NetEntityID? AnchorEntity;
    }

    /// <summary>
    /// Per-session PVS state carried through the replication loop.
    /// </summary>
    public class PvsSession
    {
        public int SessionId;
        public PvsViewBounds ViewBounds;
        public readonly System.Collections.Generic.HashSet<GameState.NetEntityID> KnownNetIds
            = new System.Collections.Generic.HashSet<GameState.NetEntityID>();
        public PvsBudget Budget;
        public uint LastSentTick;
        public bool RequestedFull;
        /// <summary>The entity this session owns (player avatar). Used for owner-only filtering.</summary>
        public GameState.NetEntityID OwnedEntity;
    }
}
