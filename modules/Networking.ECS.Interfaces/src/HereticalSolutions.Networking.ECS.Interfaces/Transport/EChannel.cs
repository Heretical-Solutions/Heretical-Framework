namespace HereticalSolutions.Networking.ECS.Transport
{
    /// <summary>
    /// Logical channel kinds for network traffic segregation.
    /// No gameplay terms (like "Position") in channel names.
    /// </summary>
    public enum EChannel : byte
    {
        /// <summary>Server → client snapshots / deltas (reliable).</summary>
        GameState = 0,
        /// <summary>Client → server acks; server → client leave-pvs / request-full responses.</summary>
        StateAck = 1,
        /// <summary>Client → server input commands.</summary>
        Input = 2,
        /// <summary>Bidirectional, networked event entities.</summary>
        Events = 3,
        /// <summary>Unreliable high-frequency state (newer-wins). Opt-in per component.</summary>
        GameStateHighFrequency = 4,
        /// <summary>Sequenced unreliable for cosmetic / throwaway data.</summary>
        LowFreqUnreliable = 5,
        /// <summary>Keep-alives, system control.</summary>
        Heartbeat = 6,
        /// <summary>Discovery responses (post-connect contexts only).</summary>
        Discovery = 7,
        /// <summary>User-defined start id.</summary>
        UserBegin = 8,
    }
}
