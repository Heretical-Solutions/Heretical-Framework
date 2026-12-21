using System;
using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.SpacePartitioning;

using HereticalSolutions.WorldStreaming;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// Editor shell of the manifest baker (spec §6 ManifestBaker): turns a
	/// <see cref="WorldSliceResult"/> plus per-renderer mesh metrics into
	/// bake cells, runs the engine-free <see cref="ManifestBakeCore"/> (with
	/// optional HLOD pyramid cells and rewired parent links), and writes the
	/// versioned JSON manifest through the existing
	/// <see cref="StreamingManifestSerializer"/>.
	/// </summary>
	public static class ManifestBaker
	{
		/// <summary>
		/// Counts the vertices and triangles of every mesh under a renderer
		/// (mesh filters; skinned meshes count their shared mesh).
		/// </summary>
		public static void MeasureMeshMetrics(
			Renderer renderer,
			out int vertices,
			out int triangles)
		{
			vertices = 0;
			triangles = 0;

			if (renderer == null)
				return;

			if (renderer is SkinnedMeshRenderer skinned)
			{
				Mesh mesh = skinned.sharedMesh;

				if (mesh != null)
				{
					vertices += mesh.vertexCount;

					for (int s = 0; s < mesh.subMeshCount; s++)
						triangles += (int)(mesh.GetIndexCount(s) / 3u);
				}

				return;
			}

			MeshFilter filter = renderer.GetComponent<MeshFilter>();

			if (filter != null && filter.sharedMesh != null)
			{
				Mesh mesh = filter.sharedMesh;

				vertices += mesh.vertexCount;

				for (int s = 0; s < mesh.subMeshCount; s++)
					triangles += (int)(mesh.GetIndexCount(s) / 3u);
			}
		}

		/// <summary>
		/// Converts a slice result into bake cells (one asset entry per
		/// distinct content key per cell, geometry role, estimates from the
		/// mesh metrics).
		/// </summary>
		public static List<ManifestBakeCell> BuildBakeCells(
			WorldSliceResult slice,
			IReadOnlyList<RendererSliceInfo> renderers,
			IReadOnlyDictionary<string, string> parentByCellKey = null)
		{
			var result = new List<ManifestBakeCell>(slice.Cells.Count);

			for (int c = 0; c < slice.Cells.Count; c++)
			{
				WorldSliceCell cell = slice.Cells[c];

				// One asset per distinct content key, accumulating the
				// metrics of every renderer contributing that key.
				var metrics = new Dictionary<string, Vector2Int>(
					StringComparer.Ordinal);

				var boundsByKey = new Dictionary<string, SpacePartitioning.AABB3>(
					StringComparer.Ordinal);

				for (int i = 0; i < cell.ItemIndices.Count; i++)
				{
					RendererSliceInfo info = renderers[cell.ItemIndices[i]];

					MeasureMeshMetrics(info.Renderer, out int v, out int t);

					if (metrics.TryGetValue(info.ContentKey, out Vector2Int acc))
						metrics[info.ContentKey] = new Vector2Int(acc.x + v, acc.y + t);
					else
						metrics[info.ContentKey] = new Vector2Int(v, t);

					if (boundsByKey.TryGetValue(info.ContentKey, out SpacePartitioning.AABB3 merged))
						boundsByKey[info.ContentKey] = merged.Encapsulate(in info.WorldBounds);
					else
						boundsByKey[info.ContentKey] = info.WorldBounds;
				}

				var assets = new List<ManifestBakeAsset>(metrics.Count);

				foreach (KeyValuePair<string, Vector2Int> pair in metrics)
				{
					SpacePartitioning.AABB3 bounds = boundsByKey[pair.Key];

					assets.Add(
						new ManifestBakeAsset(
							pair.Key,
							StreamingAssetRole.Geometry,
							"geometry",
							in bounds,
							pair.Value.x,
							pair.Value.y));
				}

				string parentKey = null;

				parentByCellKey?.TryGetValue(cell.Key, out parentKey);

				result.Add(
					new ManifestBakeCell(
						cell.Key,
						parentKey,
						0,
						in cell.Bounds,
						assets.ToArray(),
						cell.Flags));
			}

			return result;
		}

		/// <summary>
		/// Converts the write-back assignments on the scene's
		/// <see cref="StreamingCellAuthoring"/> components into bake cells —
		/// the AUTHORITATIVE bake input (the manifest contains exactly what
		/// the components carry: authoring overrides win, spec §6). Grid-keyed
		/// cells get grid-aligned bounds; override-only cells get the union
		/// of their items' bounds.
		/// </summary>
		public static List<ManifestBakeCell> BuildBakeCellsFromAssignments(
			IReadOnlyList<RendererSliceInfo> renderers,
			in WorldSliceSettings settings,
			IReadOnlyDictionary<string, string> parentByCellKey = null)
		{
			settings.Validate();

			// Group renderer indices per cell key.
			var itemsByKey = new Dictionary<string, List<int>>(
				StringComparer.Ordinal);

			var flagsByKey = new Dictionary<string, StreamingCellFlags>(
				StringComparer.Ordinal);

			for (int i = 0; i < renderers.Count; i++)
			{
				StreamingCellAuthoring authoring = renderers[i].Authoring;

				if (authoring == null)
					continue;

				string[] keys =
					authoring.HasOverride
						? authoring.OverrideCellKeys
						: authoring.AssignmentKeys;

				for (int k = 0; k < keys.Length; k++)
				{
					string key = keys[k];

					if (string.IsNullOrEmpty(key))
						continue;

					if (!itemsByKey.TryGetValue(key, out List<int> list))
					{
						list = new List<int>();

						itemsByKey.Add(key, list);

						flagsByKey.Add(key, StreamingCellFlags.None);
					}

					if (!list.Contains(i))
						list.Add(i);

					flagsByKey[key] |= authoring.CellFlags;
				}
			}

			var keysOrdered = new List<string>(itemsByKey.Keys);

			keysOrdered.Sort(StringComparer.Ordinal);

			var result = new List<ManifestBakeCell>(keysOrdered.Count);

			foreach (string key in keysOrdered)
			{
				List<int> itemIndices = itemsByKey[key];

				// Cell bounds: grid-aligned for grid keys, the item union
				// otherwise.
				// Cell bounds: grid-aligned for grid keys, the item union
				// otherwise.
				bool isGridKey = WorldSliceCore.TryParseGridCellKey(
					key, out int level, out int x, out int y, out int z);

				AABB3 cellBounds = isGridKey
					? WorldSliceCore.GridCellBounds(in settings, level, x, y, z)
					: renderers[itemIndices[0]].WorldBounds;

				var metrics = new Dictionary<string, Vector2Int>(
					StringComparer.Ordinal);

				var boundsByKey = new Dictionary<string, AABB3>(
					StringComparer.Ordinal);

				for (int i = 0; i < itemIndices.Count; i++)
				{
					RendererSliceInfo info = renderers[itemIndices[i]];

					if (!isGridKey)
						cellBounds = cellBounds.Encapsulate(in info.WorldBounds);

					MeasureMeshMetrics(info.Renderer, out int v, out int t);

					if (metrics.TryGetValue(info.ContentKey, out Vector2Int acc))
						metrics[info.ContentKey] = new Vector2Int(acc.x + v, acc.y + t);
					else
						metrics[info.ContentKey] = new Vector2Int(v, t);

					if (boundsByKey.TryGetValue(info.ContentKey, out AABB3 merged))
						boundsByKey[info.ContentKey] = merged.Encapsulate(in info.WorldBounds);
					else
						boundsByKey[info.ContentKey] = info.WorldBounds;
				}

				var assets = new List<ManifestBakeAsset>(metrics.Count);

				foreach (KeyValuePair<string, Vector2Int> pair in metrics)
				{
					AABB3 bounds = boundsByKey[pair.Key];

					assets.Add(
						new ManifestBakeAsset(
							pair.Key,
							StreamingAssetRole.Geometry,
							"geometry",
							in bounds,
							pair.Value.x,
							pair.Value.y));
				}

				string parentKey = null;

				parentByCellKey?.TryGetValue(key, out parentKey);

				result.Add(
					new ManifestBakeCell(
						key,
						parentKey,
						0,
						in cellBounds,
						assets.ToArray(),
						flagsByKey[key]));
			}

			return result;
		}

		/// <summary>
		/// Full editor bake: bake cells (+ optional pyramid cells) → manifest
		/// → validation → report. NOTE: the pyramid cells are APPENDED to
		/// the <paramref name="bakeCells"/> list (the caller's list grows).
		/// </summary>
		public static StreamingManifest Bake(
			List<ManifestBakeCell> bakeCells,
			List<ManifestBakeCell> pyramidCells,
			float wideAssetTileSize,
			float wideAssetFactor,
			out ManifestBakeReport report)
		{
			if (pyramidCells != null && pyramidCells.Count > 0)
				bakeCells.AddRange(pyramidCells);

			return ManifestBakeCore.Bake(
				bakeCells,
				wideAssetTileSize,
				wideAssetFactor,
				out report);
		}

		/// <summary>
		/// Writes the manifest as versioned canonical JSON (schema 1) to
		/// <paramref name="path"/> — the user-chosen path from the window's
		/// save panel.
		/// </summary>
		public static void WriteJson(StreamingManifest manifest, string path)
		{
			string json = StreamingManifestSerializer.Serialize(manifest);

			string directory = System.IO.Path.GetDirectoryName(path);

			if (!string.IsNullOrEmpty(directory))
				System.IO.Directory.CreateDirectory(directory);

			System.IO.File.WriteAllText(path, json);

			// Refresh so an in-project manifest shows up immediately.
			string normalized = path.Replace('\\', '/');

			if (normalized.StartsWith(
					Application.dataPath.Replace('\\', '/'),
					StringComparison.Ordinal)
				|| normalized.StartsWith("Assets/", StringComparison.Ordinal)
				|| normalized == "Assets")
			{
				UnityEditor.AssetDatabase.Refresh();
			}
		}
	}
}
