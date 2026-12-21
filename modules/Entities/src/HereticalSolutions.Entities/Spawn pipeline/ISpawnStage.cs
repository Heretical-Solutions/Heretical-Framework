namespace HereticalSolutions.Entities
{
	/// <summary>
	/// One stage of the spawn pipeline. Games may register custom stages
	/// relative to the built-in ones (AEntityManager.AddSpawnStage).
	/// A stage that succeeds but leaves resources behind must push an undo
	/// action onto context.Cleanup so rollback can revert it.
	/// </summary>
	public interface ISpawnStage
	{
		/// <summary>Identity for ordering and error reporting.</summary>
		ESpawnStage StageId { get; }

		bool TryExecute(SpawnContext context, out string reason);
	}

	/// <summary>
	/// Handler invoked at the POST_SPAWN stage. Receives the request's
	/// DataSource for initialization-command style post-spawn wiring.
	/// </summary>
	public interface IPostSpawnHandler
	{
		void OnPostSpawn(SpawnContext context);
	}
}
