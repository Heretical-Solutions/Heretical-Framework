using UnityEngine;

using HereticalSolutions.Navmesh;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Persisted navmesh asset: display mesh + serialized Detour tile data +
	/// bake provenance. Loading this asset never re-voxelizes — the queryable
	/// navmesh is decoded from <see cref="DetourTileData"/>.
	/// </summary>
	public class NavmeshAsset : ScriptableObject
	{
		[Tooltip("Display mesh for gizmos/debug rendering.")]
		[SerializeField]
		private Mesh _displayMesh;

		[Tooltip("Serialized Detour tile data (DotRecast DtMeshSet format).")]
		[SerializeField]
		private byte[] _detourTileData;

		[Tooltip("Bake-space bounds.")]
		[SerializeField]
		private Vector3 _boundsCenter;

		[SerializeField]
		private Vector3 _boundsSize;

		[Header("Bake info")]
		[SerializeField]
		private float _cellSize;

		[SerializeField]
		private float _cellHeight;

		[SerializeField]
		private float _agentHeight;

		[SerializeField]
		private float _agentRadius;

		[SerializeField]
		private float _agentMaxClimb;

		[SerializeField]
		private float _agentMaxSlope;

		[SerializeField]
		private int _maxVertsPerPoly = 6;

		[SerializeField]
		private string _dotRecastVersion = "";

		[SerializeField]
		private string _sourceScenePath = "";

		public Mesh DisplayMesh => _displayMesh;

		public byte[] DetourTileData => _detourTileData;

		public Vector3 BoundsCenter => _boundsCenter;

		public Vector3 BoundsSize => _boundsSize;

		public NavmeshBakeInfo BakeInfo => new NavmeshBakeInfo(
			_cellSize, _cellHeight, _agentHeight, _agentRadius, _agentMaxClimb, _agentMaxSlope, _dotRecastVersion);

		public int MaxVertsPerPoly => _maxVertsPerPoly;

		public string SourceScenePath => _sourceScenePath;

		/// <summary>Whether the asset carries everything needed to serve queries.</summary>
		public bool HasData => _displayMesh != null && _detourTileData != null && _detourTileData.Length > 0;

		/// <summary>
		/// Populates the asset from a bake. Called by NavmeshBaker only.
		/// </summary>
		internal void Populate(
			Mesh displayMesh,
			byte[] detourTileData,
			NavmeshBounds bounds,
			NavmeshBakeInfo bakeInfo,
			int maxVertsPerPoly,
			string sourceScenePath)
		{
			_displayMesh = displayMesh;
			_detourTileData = detourTileData;
			_boundsCenter = new Vector3(bounds.Center.X, bounds.Center.Y, bounds.Center.Z);
			_boundsSize = new Vector3(bounds.Size.X, bounds.Size.Y, bounds.Size.Z);
			_cellSize = bakeInfo.CellSize;
			_cellHeight = bakeInfo.CellHeight;
			_agentHeight = bakeInfo.AgentHeight;
			_agentRadius = bakeInfo.AgentRadius;
			_agentMaxClimb = bakeInfo.AgentMaxClimb;
			_agentMaxSlope = bakeInfo.AgentMaxSlope;
			_dotRecastVersion = bakeInfo.DotRecastVersion ?? "";
			_maxVertsPerPoly = maxVertsPerPoly;
			_sourceScenePath = sourceScenePath ?? "";
		}

		/// <summary>
		/// The bake-space bounds as an engine-agnostic DTO.
		/// </summary>
		public NavmeshBounds GetBounds()
		{
			return new NavmeshBounds(
				new System.Numerics.Vector3(_boundsCenter.x, _boundsCenter.y, _boundsCenter.z),
				new System.Numerics.Vector3(_boundsSize.x, _boundsSize.y, _boundsSize.z));
		}
	}
}
