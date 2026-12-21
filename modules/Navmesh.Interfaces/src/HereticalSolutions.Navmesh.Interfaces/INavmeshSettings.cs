namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Read-only view of navmesh generation parameters. The navmesh builder
	/// package ships the mutable settings POCO with the semantics of each field.
	/// </summary>
	public interface INavmeshSettings
	{
		float CellSize { get; }

		float CellHeight { get; }

		float AgentHeight { get; }

		float AgentRadius { get; }

		float AgentMaxClimb { get; }

		float AgentMaxSlope { get; }

		int RegionMinSize { get; }

		int RegionMergeSize { get; }

		float EdgeMaxLen { get; }

		float EdgeMaxError { get; }

		float DetailSampleDist { get; }

		float DetailSampleMaxError { get; }

		bool UseDetailMesh { get; }
	}
}