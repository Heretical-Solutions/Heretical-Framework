using UnityEngine;

using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Pathfinding.Navmesh;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// A baked navmesh surface: holds the bake configuration, collects geometry,
	/// persists the result into a <see cref="NavmeshAsset"/>, and lazily serves a
	/// shared queryable navmesh to consumers.
	/// </summary>
	/// <remarks>
	/// <para>Lifecycle rule: enabling this component never re-voxelizes. The
	/// queryable is decoded from the persisted asset on first access. Baking only
	/// happens via <see cref="Bake"/> (inspector button / context menu / explicit
	/// runtime call) or the static <see cref="NavmeshBaker"/>.</para>
	/// <para>World/Local space: in Local space the navmesh is baked in the
	/// transform's local frame and world alignment follows the transform live
	/// (moving platforms) without rebuilding native data.</para>
	/// </remarks>
	public class NavmeshSurface : MonoBehaviour
	{
		[Header("Geometry source")]
		[Tooltip("Where input geometry is collected from.")]
		[SerializeField]
		private NavmeshGeometrySourceMode _sourceMode = NavmeshGeometrySourceMode.BoundsOverlap;

		[Tooltip("Layers included in BoundsOverlap / Children collection.")]
		[SerializeField]
		private LayerMask _layerMask = ~0;

		[Header("Bounds (BoundsOverlap mode)")]
		[SerializeField]
		private Vector3 _boundsCenter = Vector3.zero;

		[SerializeField]
		private Vector3 _boundsSize = new Vector3(50f, 10f, 50f);

		[Header("Bake space")]
		[Tooltip("World: static level geometry. Local: navmesh follows this transform (moving platforms).")]
		[SerializeField]
		private NavmeshSpace _space = NavmeshSpace.World;

		[Header("Generation settings")]
		[SerializeField]
		private NavmeshSettingsSurrogate _settings = new NavmeshSettingsSurrogate();

		[Header("Persistence")]
		[Tooltip("Baked navmesh asset. Assigned automatically by the editor bake button; may be assigned manually for runtime-only scenes.")]
		[SerializeField]
		private NavmeshAsset _asset;

		[Header("Debug")]
		[SerializeField]
		private bool _showGizmos = true;

		[SerializeField]
		private Color _fillColor = new Color(0f, 0.8f, 1f, 0.35f);

		[SerializeField]
		private Color _wireColor = new Color(0f, 0.5f, 0.7f, 0.9f);

		[SerializeField]
		private bool _showBounds = true;

		private ILogger _logger;

		// Frozen at bake time: defines the bake space. Identity for World space.
		private Matrix4x4 _bakeTransform = Matrix4x4.identity;

		private HereticalSolutions.Pathfinding.Navmesh.DetourNavmesh _queryable;

		public NavmeshGeometrySourceMode SourceMode => _sourceMode;

		public LayerMask LayerMask => _layerMask;

		public NavmeshSettingsSurrogate Settings => _settings;

		public NavmeshAsset Asset => _asset;

		public NavmeshSpace Space => _space;

		/// <summary>
		/// World-space → bake-space transform. Identity in World space; the
		/// (frozen) inverse local matrix in Local space.
		/// </summary>
		public Matrix4x4 WorldToBake => _space == NavmeshSpace.Local ? _bakeTransform : Matrix4x4.identity;

		/// <summary>
		/// Bake-space → world transform, updated live from the current transform
		/// in Local space so gizmos/queries follow a moving platform.
		/// </summary>
		public Matrix4x4 BakeToWorld =>
			_space == NavmeshSpace.Local
				? transform.localToWorldMatrix * _bakeTransform.inverse
				: Matrix4x4.identity;

		private ILogger Logger
		{
			get
			{
				if (_logger == null)
					_logger = LoggerFactoryUnity.BuildDefaultUnityLogger<NavmeshSurface>();
				return _logger;
			}
		}

		/// <summary>
		/// The bake bounds in bake space.
		/// </summary>
		public NavmeshBounds GetBakeBounds()
		{
			if (_sourceMode == NavmeshGeometrySourceMode.BoundsOverlap)
			{
				// Bounds are authored in world space; convert the center into bake space.
				var center = WorldToBake.MultiplyPoint3x4(_boundsCenter);

				return new NavmeshBounds(
					new System.Numerics.Vector3(center.x, center.y, center.z),
					new System.Numerics.Vector3(_boundsSize.x, _boundsSize.y, _boundsSize.z));
			}

			// SelfMesh / Children: derive from collected renderers.
			var combined = new Bounds();
			bool any = false;

			foreach (var renderer in GetComponentsInChildren<Renderer>(false))
			{
				var b = renderer.bounds;
				var centerB = WorldToBake.MultiplyPoint3x4(b.center);
				var converted = new Bounds(centerB, Vector3.Scale(WorldToBake.lossyScale, b.size));

				if (!any)
				{
					combined = converted;
					any = true;
				}
				else
				{
					combined.Encapsulate(converted);
				}
			}

			if (!any)
				combined = new Bounds(transform.position, Vector3.one * 10f);

			// Pad vertically so agents/ledges above the floor are captured.
			combined.Expand(new Vector3(0.5f, 4f, 0.5f));

			return new NavmeshBounds(
				new System.Numerics.Vector3(combined.center.x, combined.center.y, combined.center.z),
				new System.Numerics.Vector3(combined.size.x, combined.size.y, combined.size.z));
		}

		/// <summary>
		/// The shared queryable navmesh, built lazily from the persisted asset on
		/// first access. Never re-voxelizes. Returns an invalid queryable when no
		/// asset is baked yet — check IsValid.
		/// </summary>
		public DetourNavmesh GetOrCreateQueryable()
		{
			if (_queryable != null && _queryable.IsValid)
				return _queryable;

			if (_asset == null || !_asset.HasData)
			{
				Logger.LogWarning($"'{name}': no baked navmesh asset assigned. Bake from the inspector or via NavmeshBaker.");
				_queryable = DetourNavmesh.FromTileData(null, default, 6, Logger);
				return _queryable;
			}

			_queryable = DetourNavmesh.FromTileData(
				_asset.DetourTileData,
				_asset.GetBounds(),
				_asset.MaxVertsPerPoly,
				Logger);

			return _queryable;
		}

		/// <summary>
		/// Whether the persisted bake info matches the current settings. The
		/// editor surfaces this as an inspector warning (stale bake).
		/// </summary>
		public bool IsBakeStale()
		{
			if (_asset == null || !_asset.HasData)
				return true;

			var info = _asset.BakeInfo;

			return !Mathf.Approximately(info.CellSize, _settings.CellSize)
				|| !Mathf.Approximately(info.CellHeight, _settings.CellHeight)
				|| !Mathf.Approximately(info.AgentHeight, _settings.AgentHeight)
				|| !Mathf.Approximately(info.AgentRadius, _settings.AgentRadius)
				|| !Mathf.Approximately(info.AgentMaxClimb, _settings.AgentMaxClimb)
				|| !Mathf.Approximately(info.AgentMaxSlope, _settings.AgentMaxSlope);
		}

		/// <summary>
		/// Bakes this surface now (editor button / context menu / explicit runtime
		/// call). Freezes the bake transform in Local space. Returns the asset on
		/// success, null on failure.
		/// </summary>
		public NavmeshAsset Bake()
		{
			if (_space == NavmeshSpace.Local)
				_bakeTransform = transform.worldToLocalMatrix;

			var asset = NavmeshBaker.Bake(this, Logger);

			if (asset != null)
			{
				_asset = asset;

				// Invalidate the cached queryable so the next access decodes the
				// fresh tile data.
				_queryable?.Dispose();
				_queryable = null;
			}

			return asset;
		}

		/// <summary>Clears the baked asset reference and cached queryable.</summary>
		public void ClearBaked()
		{
			_queryable?.Dispose();
			_queryable = null;
			_asset = null;
		}

		private void OnDestroy()
		{
			_queryable?.Dispose();
			_queryable = null;
		}

		private void OnDrawGizmos()
		{
			if (!_showGizmos || !isActiveAndEnabled)
				return;

			if (_showBounds && _sourceMode == NavmeshGeometrySourceMode.BoundsOverlap)
			{
				// Bounds are authored in world space.
				Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
				Gizmos.DrawWireCube(_boundsCenter, _boundsSize);
			}

			var mesh = _asset != null ? _asset.DisplayMesh : null;
			if (mesh == null || mesh.vertexCount == 0 || mesh.triangles.Length == 0)
				return;

			int triangleCount = mesh.triangles.Length / 3;
			if (triangleCount <= 0 || mesh.triangles.Length % 3 != 0)
				return;

			int vertexCount = mesh.vertexCount;
			for (int i = 0; i < triangleCount; i++)
			{
				int i0 = mesh.triangles[i * 3];
				int i1 = mesh.triangles[i * 3 + 1];
				int i2 = mesh.triangles[i * 3 + 2];

				if ((uint)i0 >= (uint)vertexCount || (uint)i1 >= (uint)vertexCount || (uint)i2 >= (uint)vertexCount)
					continue;

				var v0 = BakeToWorld.MultiplyPoint3x4(mesh.vertices[i0]);
				var v1 = BakeToWorld.MultiplyPoint3x4(mesh.vertices[i1]);
				var v2 = BakeToWorld.MultiplyPoint3x4(mesh.vertices[i2]);

				DrawGizmoTriangle(v0, v1, v2);
			}
		}

		private void DrawGizmoTriangle(Vector3 a, Vector3 b, Vector3 c)
		{
			Gizmos.color = _wireColor;
			Gizmos.DrawLine(a, b);
			Gizmos.DrawLine(b, c);
			Gizmos.DrawLine(c, a);

			var center = (a + b + c) / 3f;
			var normal = Vector3.Cross(b - a, c - a).normalized;

			// Fan the triangle towards its centroid for a cheap fill read.
			Gizmos.color = _fillColor;
			var shrink = 0.35f;
			Gizmos.DrawLine(Vector3.Lerp(a, center, shrink), Vector3.Lerp(b, center, shrink));
			Gizmos.DrawLine(Vector3.Lerp(b, center, shrink), Vector3.Lerp(c, center, shrink));
			Gizmos.DrawLine(Vector3.Lerp(c, center, shrink), Vector3.Lerp(a, center, shrink));

			Gizmos.color = new Color(1f, 1f, 1f, 0.2f);
			Gizmos.DrawLine(center, center + normal * 0.15f);
		}
	}
}
