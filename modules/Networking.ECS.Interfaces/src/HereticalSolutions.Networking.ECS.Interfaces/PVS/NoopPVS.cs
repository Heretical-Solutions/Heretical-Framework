namespace HereticalSolutions.Networking.ECS.PVS
{
    /// <summary>
    /// PVS implementation used in Local mode: never returns anything, never consulted.
    /// Exists so the replication loop has a valid object to hold when replication is off.
    /// </summary>
    public sealed class NoopPVS : IPotentiallyVisibleSet
    {
        public static readonly NoopPVS Instance = new NoopPVS();

        public string Name => "Noop";

        public void BeginTick(object world, uint netTick) { }
        public void GatherVisible(object session, System.Collections.Generic.ICollection<GameState.NetEntityID> into) { }
        public void EndTick() { }
        public void AddOverride(int sessionId, GameState.NetEntityID entity) { }
        public void RemoveOverride(int sessionId, GameState.NetEntityID entity) { }
        public void AddGlobalOverride(GameState.NetEntityID entity) { }
        public void RemoveGlobalOverride(GameState.NetEntityID entity) { }
    }
}
