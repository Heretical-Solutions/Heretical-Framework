namespace HereticalSolutions.Networking.ECS.Events
{
    /// <summary>
    /// Marker component that identifies an entity as a networked event.
    /// Networked events are ephemeral entities that are replicated once and then despawned.
    /// </summary>
    public struct NetworkedEventComponent
    {
        public byte HopsRemaining;
        public byte SourceSession;
        public ushort SimTick;
        public byte Flags;
    }
}
