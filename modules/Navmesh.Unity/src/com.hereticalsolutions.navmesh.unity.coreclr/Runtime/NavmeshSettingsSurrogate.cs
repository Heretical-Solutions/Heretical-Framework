using UnityEngine;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Inspector-facing surrogate for <see cref="NavmeshSettings"/> with
	/// serialization attributes and tooltips. Copies into the engine-agnostic
	/// POCO at bake time, keeping the core free of UnityEngine references.
	/// </summary>
	[System.Serializable]
	public class NavmeshSettingsSurrogate
	{
		[Tooltip("Voxel size (XZ). Larger = coarser/simpler navmesh, fewer triangles but less accuracy.")]
		public float CellSize = 0.3f;

		[Tooltip("Voxel height (Y). Larger = less vertical resolution. Typically CellSize / 2.")]
		public float CellHeight = 0.2f;

		[Tooltip("Agent height. Minimum vertical clearance the agent needs to walk through.")]
		public float AgentHeight = 1.5f;

		[Tooltip("Agent radius. Navmesh is eroded by this amount away from walls/ledges.")]
		public float AgentRadius = 0.4f;

		[Tooltip("Max step height the agent can climb (e.g. stairs).")]
		public float AgentMaxClimb = 0.3f;

		[Tooltip("Max slope in degrees the agent can walk. Steeper surfaces are excluded.")]
		[Range(0f, 90f)]
		public float AgentMaxSlope = 45.0f;

		[Tooltip("Minimum region size (in voxel cells). Regions smaller than this are removed as noise.")]
		public int RegionMinSize = 8;

		[Tooltip("Regions smaller than this (in voxel cells) are merged into neighbours.")]
		public int RegionMergeSize = 20;

		[Tooltip("Max length of polygon edges along mesh borders. Longer edges are split.")]
		public float EdgeMaxLen = 12.0f;

		[Tooltip("Max deviation (in voxels) the simplified contour may differ from the raw contour.")]
		public float EdgeMaxError = 1.3f;

		[Tooltip("Detail mesh sample distance. 0 disables detail mesh entirely.")]
		public float DetailSampleDist = 6.0f;

		[Tooltip("Max height error the detail mesh may have from the heightfield.")]
		public float DetailSampleMaxError = 1.0f;

		[Tooltip("When true: navmesh uses the dense detail mesh (follows terrain height closely, many more triangles). When false: coarse polygon mesh (flat polygons, far fewer triangles).")]
		public bool UseDetailMesh = false;

		/// <summary>Copies the surrogate into the engine-agnostic settings POCO.</summary>
		public NavmeshSettings ToSettings()
		{
			return new NavmeshSettings
			{
				CellSize = CellSize,
				CellHeight = CellHeight,
				AgentHeight = AgentHeight,
				AgentRadius = AgentRadius,
				AgentMaxClimb = AgentMaxClimb,
				AgentMaxSlope = AgentMaxSlope,
				RegionMinSize = RegionMinSize,
				RegionMergeSize = RegionMergeSize,
				EdgeMaxLen = EdgeMaxLen,
				EdgeMaxError = EdgeMaxError,
				DetailSampleDist = DetailSampleDist,
				DetailSampleMaxError = DetailSampleMaxError,
				UseDetailMesh = UseDetailMesh,
			};
		}
	}
}
