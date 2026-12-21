namespace HereticalSolutions.Networking.ECS.GameState
{
    /// <summary>
    /// Client-side ring buffer of received snapshots awaiting application, in tick order.
    /// </summary>
    public interface IStateBuffer
    {
        /// <summary>Enqueue a state. False when duplicate, too old, or full.</summary>
        bool TryAdd(in GameState state);

        /// <summary>Fetch the earliest pending state with ToTick &gt; <paramref name="afterTick"/>.</summary>
        bool TryGetNext(uint afterTick, out GameState state);

        /// <summary>Drop all states with ToTick &lt;= <paramref name="acknowledgedTick"/>.</summary>
        void PruneUpTo(uint acknowledgedTick);

        /// <summary>Force the next apply to request a full snapshot.</summary>
        void RequestFull();

        /// <summary>Acknowledge receipt of a full snapshot; clears the pending request flag.</summary>
        void ClearFullRequest();

        /// <summary>True when a full snapshot has been requested and not yet received.</summary>
        bool FullRequested { get; }

        void Clear();
        int Count { get; }
    }
}
