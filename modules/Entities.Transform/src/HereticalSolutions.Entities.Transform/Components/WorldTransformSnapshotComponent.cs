namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// Resolved world transform plus change version, for consumers that
	/// persist resolver output on entities (render snapshot write-back,
	/// bounds/culling skip logic, replication). Write it from
	/// <see cref="WorldTransformResolver.TryGetWorldTransform"/> results;
	/// the version bumps only on an actual matrix change.
	/// </summary>
	public struct WorldTransformSnapshotComponent
	{
		/// <summary>The resolved snapshot.</summary>
		public WorldTransformSnapshot Snapshot;
	}
}