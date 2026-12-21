namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Replication/simulation scope of an entity, fixed at spawn.
	/// Replicated: full networking lifecycle; only these enter the packer/PVS.
	/// LocalSim: ticks in the fixed-step sim graph and snapshots, never networked.
	/// VisualOnly: presentation layer only; skipped by sim graph, snapshots, rollback, replication.
	/// </summary>
	public enum EEntityScope
	{
		REPLICATED = 0,
		LOCAL_SIM = 1,
		VISUAL_ONLY = 2
	}
}
