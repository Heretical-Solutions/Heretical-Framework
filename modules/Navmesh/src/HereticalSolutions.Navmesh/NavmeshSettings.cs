using System.Collections.Generic;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Mutable navmesh generation parameters. Pure POCO — engine-specific
	/// serialization (Unity inspector attributes) lives on a surrogate in the
	/// Unity layer, keeping this core engine-agnostic.
	/// </summary>
	public class NavmeshSettings : INavmeshSettings
	{
		/// <summary>XZ voxel size. Larger values produce a coarser, simpler navmesh with fewer triangles but less spatial accuracy.</summary>
		public float CellSize { get; set; } = 0.3f;

		/// <summary>Y voxel size. Larger values reduce vertical resolution. Typically CellSize / 2.</summary>
		public float CellHeight { get; set; } = 0.2f;

		/// <summary>Minimum vertical clearance an agent needs to walk through a space.</summary>
		public float AgentHeight { get; set; } = 1.5f;

		/// <summary>Agent radius. The navmesh is eroded by this amount away from walls and ledges.</summary>
		public float AgentRadius { get; set; } = 0.4f;

		/// <summary>Maximum step height an agent can climb (e.g. stairs).</summary>
		public float AgentMaxClimb { get; set; } = 0.3f;

		/// <summary>Maximum walkable slope in degrees. Steeper surfaces are excluded.</summary>
		public float AgentMaxSlope { get; set; } = 45.0f;

		/// <summary>Minimum region size (in voxel cells). Regions smaller than this are removed as noise.</summary>
		public int RegionMinSize { get; set; } = 8;

		/// <summary>Regions smaller than this (in voxel cells) are merged into neighbours.</summary>
		public int RegionMergeSize { get; set; } = 20;

		/// <summary>Maximum length of polygon edges along mesh borders. Longer edges are split.</summary>
		public float EdgeMaxLen { get; set; } = 12.0f;

		/// <summary>Maximum deviation (in voxels) the simplified contour may differ from the raw contour.</summary>
		public float EdgeMaxError { get; set; } = 1.3f;

		/// <summary>Distance between detail-mesh height samples. 0 disables the detail mesh entirely.</summary>
		public float DetailSampleDist { get; set; } = 6.0f;

		/// <summary>Maximum height error the detail mesh may have from the heightfield.</summary>
		public float DetailSampleMaxError { get; set; } = 1.0f;

		/// <summary>
		/// When true, the generated navmesh uses the dense detail mesh (better
		/// follows terrain height, many more triangles). When false, the coarse
		/// polygon mesh is used (far fewer triangles, flat polygons).
		/// </summary>
		public bool UseDetailMesh { get; set; } = false;

		/// <summary>
		/// Checks the settings for values that would break or degenerate a build,
		/// appending human-readable issues to <paramref name="issues"/>.
		/// </summary>
		/// <returns>True when no issues were found.</returns>
		public bool Validate(List<string> issues)
		{
			if (issues == null)
				issues = new List<string>();

			int before = issues.Count;

			if (!(CellSize > 0f) || float.IsNaN(CellSize))
				issues.Add($"{nameof(CellSize)} must be a positive finite number, was {CellSize}.");

			if (!(CellHeight > 0f) || float.IsNaN(CellHeight))
				issues.Add($"{nameof(CellHeight)} must be a positive finite number, was {CellHeight}.");

			if (!(AgentHeight > 0f) || float.IsNaN(AgentHeight))
				issues.Add($"{nameof(AgentHeight)} must be a positive finite number, was {AgentHeight}.");

			if (AgentRadius < 0f || float.IsNaN(AgentRadius))
				issues.Add($"{nameof(AgentRadius)} must be a non-negative finite number, was {AgentRadius}.");

			if (AgentMaxClimb < 0f || float.IsNaN(AgentMaxClimb))
				issues.Add($"{nameof(AgentMaxClimb)} must be a non-negative finite number, was {AgentMaxClimb}.");

			if (AgentMaxSlope < 0f || AgentMaxSlope > 90f || float.IsNaN(AgentMaxSlope))
				issues.Add($"{nameof(AgentMaxSlope)} must be within [0, 90] degrees, was {AgentMaxSlope}.");

			if (RegionMinSize < 0)
				issues.Add($"{nameof(RegionMinSize)} must be non-negative, was {RegionMinSize}.");

			if (RegionMergeSize < 0)
				issues.Add($"{nameof(RegionMergeSize)} must be non-negative, was {RegionMergeSize}.");

			if (EdgeMaxLen < 0f || float.IsNaN(EdgeMaxLen))
				issues.Add($"{nameof(EdgeMaxLen)} must be a non-negative finite number, was {EdgeMaxLen}.");

			if (EdgeMaxError < 0f || float.IsNaN(EdgeMaxError))
				issues.Add($"{nameof(EdgeMaxError)} must be a non-negative finite number, was {EdgeMaxError}.");

			if (DetailSampleDist < 0f || float.IsNaN(DetailSampleDist))
				issues.Add($"{nameof(DetailSampleDist)} must be a non-negative finite number, was {DetailSampleDist}.");

			if (DetailSampleMaxError < 0f || float.IsNaN(DetailSampleMaxError))
				issues.Add($"{nameof(DetailSampleMaxError)} must be a non-negative finite number, was {DetailSampleMaxError}.");

			return issues.Count == before;
		}
	}
}