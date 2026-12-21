namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Immutable record of the settings and provenance a navmesh was actually
	/// baked with. Echoed onto <see cref="INavmesh"/> so consumers and tooling can
	/// detect configuration mismatches (e.g. agent dimensions changed since bake)
	/// without re-running the builder.
	/// </summary>
	public readonly struct NavmeshBakeInfo
	{
		public float CellSize { get; }

		public float CellHeight { get; }

		public float AgentHeight { get; }

		public float AgentRadius { get; }

		public float AgentMaxClimb { get; }

		public float AgentMaxSlope { get; }

		/// <summary>
		/// Version string of the DotRecast build that produced the navmesh, used
		/// by persistence layers to detect format drift after package upgrades.
		/// </summary>
		public string DotRecastVersion { get; }

		public NavmeshBakeInfo(
			float cellSize,
			float cellHeight,
			float agentHeight,
			float agentRadius,
			float agentMaxClimb,
			float agentMaxSlope,
			string dotRecastVersion)
		{
			CellSize = cellSize;
			CellHeight = cellHeight;
			AgentHeight = agentHeight;
			AgentRadius = agentRadius;
			AgentMaxClimb = agentMaxClimb;
			AgentMaxSlope = agentMaxSlope;
			DotRecastVersion = dotRecastVersion;
		}
	}
}