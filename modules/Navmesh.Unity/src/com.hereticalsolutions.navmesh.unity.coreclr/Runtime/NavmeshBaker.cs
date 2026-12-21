using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine;
using UnityEngine.SceneManagement;

using HereticalSolutions.Pathfinding.Navmesh;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Bake orchestration shared by editor tooling and runtime on-demand baking
	/// (approved decision 3 — e.g. a unit baking an N×N area around itself).
	/// </summary>
	public static class NavmeshBaker
	{
		/// <summary>
		/// Bakes a navmesh for the given surface: collects geometry per the
		/// surface's source mode, voxelizes in bake space, builds the queryable
		/// once, and writes the result into <paramref name="surface"/>'s asset.
		/// Returns the baked asset, or null on failure.
		/// </summary>
		public static NavmeshAsset Bake(NavmeshSurface surface, ILogger logger = null)
		{
			if (surface == null)
				throw new ArgumentNullException(nameof(surface));

			var bounds = surface.GetBakeBounds();
			var worldToBake = surface.WorldToBake;

			var sources = CollectSources(surface, worldToBake, logger);
			var links = CollectLinks(surface, worldToBake, logger);

			var geometrySource = new GeometrySource(sources, links);

			var navmesh = new RecastNavmeshBuilder(logger).Build(bounds, surface.Settings.ToSettings(), geometrySource);

			if (!navmesh.IsValid)
			{
				logger?.LogWarning("NavmeshBaker: bake produced an invalid navmesh; asset not updated.");
				return null;
			}

			// Build the queryable exactly once here; its tile data is what gets
			// persisted (loads never re-voxelize).
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)navmesh).CreateQueryable();

			if (!queryable.IsValid)
			{
				logger?.LogWarning("NavmeshBaker: Detour queryable construction failed; asset not updated.");
				return null;
			}

			var tileData = queryable.EncodeTileData();
			if (tileData == null)
			{
				logger?.LogWarning("NavmeshBaker: Detour tile encoding failed; asset not updated.");
				return null;
			}

			var displayMesh = BuildDisplayMesh(navmesh, surface.name);

			var asset = surface.Asset != null
				? surface.Asset
				: ScriptableObject.CreateInstance<NavmeshAsset>();

			asset.Populate(
				displayMesh,
				tileData,
				bounds,
				navmesh.BakeInfo,
				6,
				surface.gameObject.scene.path);

			return asset;
		}

		/// <summary>
		/// Runtime on-demand bake of an arbitrary volume around a center point,
		/// independent of any surface component. Collects all meshes/colliders
		/// overlapping the bounds. Returns the pure navmesh — the caller builds
		/// (and caches) a queryable from it.
		/// </summary>
		public static INavmesh BakeBounds(
			Vector3 worldCenter,
			Vector3 worldSize,
			NavmeshSettings settings,
			ILogger logger = null)
		{
			var bounds = new NavmeshBounds(
				new System.Numerics.Vector3(worldCenter.x, worldCenter.y, worldCenter.z),
				new System.Numerics.Vector3(worldSize.x, worldSize.y, worldSize.z));

			var sources = new List<NavmeshVertexSource>();
			CollectOverlapping(worldCenter, worldSize, Matrix4x4.identity, ~0, sources, logger);

			var geometrySource = new GeometrySource(sources, new List<OffMeshLinkDefinition>());

			return new RecastNavmeshBuilder(logger).Build(bounds, settings ?? new NavmeshSettings(), geometrySource);
		}

		/// <summary>
		/// Async runtime bake: voxelization runs off the main thread; the task
		/// completes on the caller's synchronization context. Caller owns cadence
		/// and throttling.
		/// </summary>
		public static Task<INavmesh> BakeBoundsAsync(
			Vector3 worldCenter,
			Vector3 worldSize,
			NavmeshSettings settings,
			CancellationToken cancellationToken = default,
			ILogger logger = null)
		{
			// Collection is main-thread-only in Unity; do it synchronously, then
			// voxelize on a background thread.
			var bounds = new NavmeshBounds(
				new System.Numerics.Vector3(worldCenter.x, worldCenter.y, worldCenter.z),
				new System.Numerics.Vector3(worldSize.x, worldSize.y, worldSize.z));

			var sources = new List<NavmeshVertexSource>();
			CollectOverlapping(worldCenter, worldSize, Matrix4x4.identity, ~0, sources, logger);

			var geometrySource = new GeometrySource(sources, new List<OffMeshLinkDefinition>());
			var effectiveSettings = settings ?? new NavmeshSettings();

			return Task.Run(
				() =>
				{
					cancellationToken.ThrowIfCancellationRequested();
					return new RecastNavmeshBuilder(logger).Build(bounds, effectiveSettings, geometrySource);
				},
				cancellationToken);
		}

		/// <summary>Collects input geometry per the surface's source mode.</summary>
		private static List<NavmeshVertexSource> CollectSources(
			NavmeshSurface surface,
			Matrix4x4 worldToBake,
			ILogger logger)
		{
			var sources = new List<NavmeshVertexSource>();

			switch (surface.SourceMode)
			{
				case NavmeshGeometrySourceMode.SelfMesh:
				{
					var filter = surface.GetComponent<MeshFilter>();
					if (filter == null || filter.sharedMesh == null)
					{
						logger?.LogWarning($"NavmeshBaker: '{surface.name}' SelfMesh mode but no MeshFilter/sharedMesh.");
						break;
					}

					int area = ResolveArea(filter.gameObject, surface.gameObject);
					sources.Add(PrimitiveMeshes.ExtractMesh(filter.sharedMesh, worldToBake * filter.transform.localToWorldMatrix, area));
					break;
				}

				case NavmeshGeometrySourceMode.BoundsOverlap:
				{
					var bounds = surface.GetBakeBounds();
					var center = new Vector3(bounds.Center.X, bounds.Center.Y, bounds.Center.Z);
					var size = new Vector3(bounds.Size.X, bounds.Size.Y, bounds.Size.Z);

					CollectOverlapping(center, size, worldToBake, surface.LayerMask, sources, logger);
					break;
				}

				case NavmeshGeometrySourceMode.Children:
				{
					foreach (var filter in surface.GetComponentsInChildren<MeshFilter>(false))
					{
						if (filter.sharedMesh == null)
							continue;

						int area = ResolveArea(filter.gameObject, surface.gameObject);
						sources.Add(PrimitiveMeshes.ExtractMesh(filter.sharedMesh, worldToBake * filter.transform.localToWorldMatrix, area));
					}

					foreach (var collider in surface.GetComponentsInChildren<Collider>(false))
					{
						int area = ResolveArea(collider.gameObject, surface.gameObject);
						if (PrimitiveMeshes.TryExtractCollider(collider, area, worldToBake, out var source))
							sources.Add(source);
					}
					break;
				}
			}

			return sources;
		}

		/// <summary>
		/// Collects all meshes and colliders whose bounds overlap the given world
		/// AABB, filtered by <paramref name="layerMask"/>.
		/// </summary>
		private static void CollectOverlapping(
			Vector3 center,
			Vector3 size,
			Matrix4x4 worldToBake,
			int layerMask,
			List<NavmeshVertexSource> sources,
			ILogger logger)
		{
			var bounds = new Bounds(center, size);

			foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
			{
				if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
					continue;

				if (((1 << renderer.gameObject.layer) & layerMask) == 0)
					continue;

				if (!bounds.Intersects(renderer.bounds))
					continue;

				var filter = renderer.GetComponent<MeshFilter>();
				if (filter == null || filter.sharedMesh == null)
					continue;

				int area = ResolveArea(renderer.gameObject, null);
				sources.Add(PrimitiveMeshes.ExtractMesh(filter.sharedMesh, worldToBake * filter.transform.localToWorldMatrix, area));
			}

			foreach (var collider in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
			{
				if (!collider.enabled || !collider.gameObject.activeInHierarchy)
					continue;

				if (((1 << collider.gameObject.layer) & layerMask) == 0)
					continue;

				if (!bounds.Intersects(collider.bounds))
					continue;

				int area = ResolveArea(collider.gameObject, null);
				if (PrimitiveMeshes.TryExtractCollider(collider, area, worldToBake, out var source))
					sources.Add(source);
			}
		}

		/// <summary>
		/// Collects off-mesh links from the scene, converted into bake space.
		/// Links are picked up when at least one endpoint lies inside the bake
		/// bounds.
		/// </summary>
		private static List<OffMeshLinkDefinition> CollectLinks(
			NavmeshSurface surface,
			Matrix4x4 worldToBake,
			ILogger logger)
		{
			var links = new List<OffMeshLinkDefinition>();

			var bounds = surface.GetBakeBounds();
			var boundsUnity = new Bounds(
				new Vector3(bounds.Center.X, bounds.Center.Y, bounds.Center.Z),
				new Vector3(bounds.Size.X, bounds.Size.Y, bounds.Size.Z));

			foreach (var link in UnityEngine.Object.FindObjectsByType<NavmeshOffMeshLink>(FindObjectsSortMode.None))
			{
				if (!link.enabled || !link.gameObject.activeInHierarchy)
					continue;

				if (link.End == null)
				{
					logger?.LogWarning($"NavmeshBaker: '{link.name}' has no End transform; skipped.");
					continue;
				}

				if (!boundsUnity.Contains(link.transform.position)
					&& !boundsUnity.Contains(link.End.position))
					continue;

				if (!link.TryToDefinition(out var definition))
					continue;

				if (worldToBake != Matrix4x4.identity)
				{
					var start = worldToBake.MultiplyPoint3x4(link.transform.position);
					var end = worldToBake.MultiplyPoint3x4(link.End.position);

					definition.Start = new System.Numerics.Vector3(start.x, start.y, start.z);
					definition.End = new System.Numerics.Vector3(end.x, end.y, end.z);
				}

				links.Add(definition);
			}

			return links;
		}

		/// <summary>
		/// Resolves the effective area for an object: its own NavmeshAreaSource,
		/// otherwise a parent's, otherwise walkable.
		/// </summary>
		private static int ResolveArea(GameObject go, GameObject stopAt)
		{
			var current = go.transform;

			while (current != null)
			{
				var source = current.GetComponent<NavmeshAreaSource>();
				if (source != null)
					return source.Area;

				if (stopAt != null && current.gameObject == stopAt)
					break;

				current = current.parent;
			}

			return NavmeshAreas.Walkable;
		}

		/// <summary>Builds the display mesh from the baked navmesh (bake space).</summary>
		private static Mesh BuildDisplayMesh(INavmesh navmesh, string name)
		{
			var mesh = new Mesh { name = $"NavmeshDisplay_{name}" };

			var vertices = new Vector3[navmesh.Vertices.Count];
			for (int i = 0; i < vertices.Length; i++)
			{
				var v = navmesh.Vertices[i];
				vertices[i] = new Vector3(v.X, v.Y, v.Z);
			}

			var triangles = new int[navmesh.Triangles.Count];
			for (int i = 0; i < triangles.Length; i++)
				triangles[i] = navmesh.Triangles[i];

			mesh.vertices = vertices;
			mesh.triangles = triangles;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();

			return mesh;
		}

		private sealed class GeometrySource : INavmeshGeometrySource
		{
			public GeometrySource(List<NavmeshVertexSource> meshes, List<OffMeshLinkDefinition> links)
			{
				Meshes = meshes;
				OffMeshLinks = links;
			}

			public IReadOnlyList<NavmeshVertexSource> Meshes { get; }

			public IReadOnlyList<OffMeshLinkDefinition> OffMeshLinks { get; }
		}
	}
}
