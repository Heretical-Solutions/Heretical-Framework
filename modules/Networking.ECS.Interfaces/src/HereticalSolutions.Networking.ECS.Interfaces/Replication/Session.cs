using HereticalSolutions.Networking.ECS.GameState;
using HereticalSolutions.Networking.ECS.Prediction;
using HereticalSolutions.Networking.ECS.PVS;
using HereticalSolutions.Networking.ECS.Transport;

namespace HereticalSolutions.Networking.ECS.Replication
{
    /// <summary>
    /// Server-side per-connection session. Created by the handshake layer once the
    /// connection is accepted; holds everything the replication loop needs for this peer.
    /// </summary>
    public sealed class Session
    {
        /// <summary>Unique session id within this server (also the PVS session id).</summary>
        public int SessionId;

        /// <summary>Transport-level connection this session rides on.</summary>
        public IConnection Connection;

        /// <summary>Application-level player identity (Guid assigned during handshake).</summary>
        public System.Guid PlayerId;

        /// <summary>Player slot index assigned during handshake.</summary>
        public byte SlotId;

        /// <summary>Username announced during handshake.</summary>
        public string Username;

        /// <summary>PVS state: known entities, budgets, view bounds.</summary>
        public PvsSession Pvs = new PvsSession();

        /// <summary>Per-session input queue (client → server).</summary>
        public IInputBuffer Input;

        /// <summary>Last input sequence the server has applied for this session.</summary>
        public uint LastInputAck;

        /// <summary>Last net-tick this session acked (drives delta baselines).</summary>
        public uint LastAckedTick;

        /// <summary>Last net-tick a snapshot was sent to this session.</summary>
        public uint LastSentTick;

        /// <summary>True when the session has requested (or been forced into) a full snapshot.</summary>
        public bool RequestedFull;

        /// <summary>The net id of the entity this session owns (player avatar). Invalid when none.</summary>
        public NetEntityID OwnedEntity;

        /// <summary>True once the handshake completed and replication may flow.</summary>
        public bool IsReady;
    }
}
