namespace HereticalSolutions.Networking.ECS.Events
{
    /// <summary>
    /// Manages the lifecycle of networked event entities.
    /// Events are spawned, replicated, consumed by systems, then despawned.
    /// </summary>
    public interface INetworkEventEntityManager
    {
        void RaiseEvent<TPayload>(in TPayload payload, byte targetSession = 0xFF);
        void RaisePredictedEvent<TPayload>(in TPayload payload);
        void ConsumeAndDespawn(object entityDescriptor);

        /// <summary>All currently live (un-consumed) event entities.</summary>
        System.Collections.Generic.IReadOnlyList<object> PendingEvents { get; }
    }
}
