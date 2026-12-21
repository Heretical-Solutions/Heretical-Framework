using System;
using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// Editor shell of the HLOD proxy baker (spec §6 HlodProxyBaker):
	/// merges the child cells' geometry per pyramid node into one proxy
	/// mesh (baked into a prefab), measures it, applies the refusal rule
	/// via the engine-free <see cref="HlodProxyBakeCore"/>, and hands the
	/// emitted proxy cells to the manifest bake.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The merged-unsimplified proxy is the shipped default path. When the
	/// optional UnityMeshSimplifier package is present (asmdef version
	/// define <c>UNITY_MESH_SIMPLIFIER</c>), accepted proxies are
	/// simplified toward <see cref="HlodProxyBakeSettings"/>-independent
	/// per-node quality before measurement — a refused proxy retires the
	/// simplified mesh again.
	/// </para>
	/// <para>
	/// The mesh merge is performed ONCE per node (predicted triangle count
	/// = sum of the merged sources); the refusal decision therefore matches
	/// the measured mesh exactly.
	/// </para>
	/// </remarks>
	public static class HlodProxyBaker
	{
		/// <summary>
		/// Full proxy bake over a slice: pyramid build → per-node merge →
		/// refusal evaluation → hierarchy rewire → proxy prefab write.
		/// Returns the emitted proxy bake cells (to append to the manifest
		/// bake) and fills <paramref name="effectiveParentByCellKey"/> for
		/// the slice cells' parent links.
		/// </summary>
		/// <param name="slice">The slice result.</param>
		/// <param name="renderers">The sliced renderers.</param>
		/// <param name="sliceSettings">The slice settings (tile sizes).</param>
		/// <param name="settings">The proxy bake settings.</param>
		/// <param name="outputFolder">
		/// Project-relative folder for the proxy prefabs ("Assets/…"); null
		/// skips prefab writing (the manifest cells are still produced).
		/// </param>
		/// <param name="effectiveParentByCellKey">
		/// Receives the rewired parent key of every slice cell (nearest
		/// accepted ancestor, or null for roots).
		/// </param>
		/// <param name="report">The structured bake report.</param>
		public static List<ManifestBakeCell> Bake(
			WorldSliceResult slice,
			IReadOnlyList<RendererSliceInfo> renderers,
			in WorldSliceSettings sliceSettings,
			in HlodProxyBakeSettings settings,
			string outputFolder,
			Dictionary<string, string> effectiveParentByCellKey,
			out HlodProxyReport report)
		{
			if (effectiveParentByCellKey == null)
				throw new ArgumentNullException(nameof(effectiveParentByCellKey));

			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>(StringComparer.Ordinal);

			bool hasPyramid = HlodProxyBakeCore.BuildPyramid(
				slice.Cells,
				in sliceSettings,
				in settings,
				nodes,
				parentByKey);

			report = new HlodProxyReport();

			var emitted = new List<HlodProxyNode>();

			if (hasPyramid)
			{
				// Renderer lookup per cell key for the merge step.
				var renderersByCell = new Dictionary<string, List<Renderer>>(
					StringComparer.Ordinal);

				for (int c = 0; c < slice.Cells.Count; c++)
				{
					WorldSliceCell cell = slice.Cells[c];

					var list = new List<Renderer>(cell.ItemIndices.Count);

					for (int i = 0; i < cell.ItemIndices.Count; i++)
						list.Add(renderers[cell.ItemIndices[i]].Renderer);

					renderersByCell[cell.Key] = list;
				}

				var nodeByKey = new Dictionary<string, HlodProxyNode>(
					StringComparer.Ordinal);

				foreach (HlodProxyNode node in nodes)
					nodeByKey[node.Key] = node;

				// Merge every node ONCE (bottom-up merge of the slice-cell
				// renderers — the merge spans the whole subtree).
				var mergedByKey = new Dictionary<string, Mesh>(
					StringComparer.Ordinal);

				try
				{
					// Tighten vertical spans before evaluation: union of the
					// subtree's renderer bounds.
					foreach (HlodProxyNode node in nodes)
						ExpandVerticalSpan(node, slice, renderers, nodeByKey);

					report = HlodProxyBakeCore.Evaluate(
						nodes,
						key =>
						{
							long tris = 0;
							long verts = 0;

							if (renderersByCell.TryGetValue(key, out List<Renderer> list))
							{
								for (int i = 0; i < list.Count; i++)
								{
									ManifestBaker.MeasureMeshMetrics(
										list[i], out int v, out int t);

									verts += v;
									tris += t;
								}
							}

							return (tris, verts);
						},
						node =>
						{
							Mesh merged = MergeSubtree(
								node, slice, renderers, nodeByKey);

							if (merged == null)
								return (int.MaxValue, 0); // No geometry: refuse.

							mergedByKey[node.Key] = merged;

							return (CountTriangles(merged), merged.vertexCount);
						},
						in settings);

					HlodProxyBakeCore.ResolveHierarchy(
						nodes,
						parentByKey,
						effectiveParentByCellKey,
						emitted);

					// Write accepted proxies: the mesh is persisted as its
					// own asset first (a prefab cannot reference an
					// in-memory mesh), then the prefab. Persisted meshes
					// leave `mergedByKey` so the cleanup pass skips them.
					if (!string.IsNullOrEmpty(outputFolder))
					{
						foreach (HlodProxyNode node in nodes)
						{
							if (!node.Accepted)
								continue;

							if (!mergedByKey.TryGetValue(node.Key, out Mesh mesh)
								|| mesh == null)
							{
								continue;
							}

							WriteProxyPrefab(node, mesh, outputFolder);

							mergedByKey[node.Key] = null;
						}

						UnityEditor.AssetDatabase.SaveAssets();
					}
				}
				finally
				{
					// Destroy only the transient meshes (refused nodes, or
					// accepted ones never written because no output folder
					// was given).
					foreach (KeyValuePair<string, Mesh> pair in mergedByKey)
						if (pair.Value != null)
							UnityEngine.Object.DestroyImmediate(pair.Value);
				}
			}

			return HlodProxyBakeCore.BuildProxyBakeCells(emitted, in settings);
		}

		/// <summary>Counts the triangles of a mesh (all submeshes).</summary>
		public static int CountTriangles(Mesh mesh)
		{
			if (mesh == null)
				return 0;

			int triangles = 0;

			for (int s = 0; s < mesh.subMeshCount; s++)
				triangles += (int)(mesh.GetIndexCount(s) / 3u);

			return triangles;
		}

		/// <summary>
		/// Merges the geometry of every slice cell in the node's subtree
		/// into one world-placed proxy mesh (vertex positions are baked in
		/// WORLD space; the prefab sits at the origin).
		/// </summary>
		public static Mesh MergeSubtree(
			HlodProxyNode node,
			WorldSliceResult slice,
			IReadOnlyList<RendererSliceInfo> renderers,
			Dictionary<string, HlodProxyNode> nodeByKey)
		{
			var cellKeys = new HashSet<string>(StringComparer.Ordinal);

			CollectSubtreeCellKeys(node, nodeByKey, cellKeys);

			var combine = new List<CombineInstance>(64);

			for (int c = 0; c < slice.Cells.Count; c++)
			{
				WorldSliceCell cell = slice.Cells[c];

				if (!cellKeys.Contains(cell.Key))
					continue;

				for (int i = 0; i < cell.ItemIndices.Count; i++)
				{
					Renderer renderer = renderers[cell.ItemIndices[i]].Renderer;

					if (renderer == null)
						continue;

					MeshFilter filter = renderer.GetComponent<MeshFilter>();

					if (filter == null || filter.sharedMesh == null)
						continue;

					Mesh mesh = filter.sharedMesh;

					for (int s = 0; s < mesh.subMeshCount; s++)
					{
						combine.Add(
							new CombineInstance
							{
								mesh = mesh,
								subMeshIndex = s,
								transform = filter.transform.localToWorldMatrix,
							});
					}
				}
			}

			if (combine.Count == 0)
				return null;

			var merged = new Mesh
			{
				name = $"{node.Key}_merged",
			};

			if (merged.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16)
				merged.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

			merged.CombineMeshes(combine.ToArray(), true, true, false);

			// Optional simplification behind the UnityMeshSimplifier
			// version define (the merged-unsimplified proxy ships without it).
#if UNITY_MESH_SIMPLIFIER
			try
			{
				var simplifier = new UnityMeshSimplifier.MeshSimplifier(merged);

				simplifier.SimplifyMesh(0.5f);

				merged = simplifier.ToMesh();

				merged.name = $"{node.Key}_simplified";
			}
			catch (Exception exception)
			{
				Debug.LogWarning(
					$"[HlodProxyBaker] Simplification of {node.Key} failed ({exception.Message}) — keeping the merged mesh");
			}
#endif

			return merged;
		}

		private static void WriteProxyPrefab(
			HlodProxyNode node,
			Mesh mesh,
			string outputFolder)
		{
			if (!UnityEditor.AssetDatabase.IsValidFolder(outputFolder))
			{
				string parent = System.IO.Path.GetDirectoryName(outputFolder)
					?.Replace('\\', '/');

				string leaf = System.IO.Path.GetFileName(outputFolder);

				if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf))
					throw new ArgumentException(
						$"[HlodProxyBaker] Output folder '{outputFolder}' is not a project folder");

				UnityEditor.AssetDatabase.CreateFolder(parent, leaf);
			}

			string meshPath = $"{outputFolder}/{node.Key}_Proxy.mesh.asset";

			// Persist the mesh first — a prefab asset cannot reference an
			// in-memory mesh (the reference would serialize as broken).
			UnityEditor.AssetDatabase.CreateAsset(mesh, meshPath);

			string assetPath = $"{outputFolder}/{node.Key}_Proxy.prefab";

			// Baked in world space — the prefab sits at the origin.
			var go = new GameObject($"{node.Key}_Proxy");

			try
			{
				var filter = go.AddComponent<MeshFilter>();

				filter.sharedMesh = mesh;

				var renderer = go.AddComponent<MeshRenderer>();

				renderer.sharedMaterial =
					UnityEditor.AssetDatabase.GetBuiltinExtraResource<Material>(
						"Default-Diffuse.mat");

				UnityEditor.PrefabUtility.SaveAsPrefabAsset(go, assetPath);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		private static void CollectSubtreeCellKeys(
			HlodProxyNode node,
			Dictionary<string, HlodProxyNode> nodeByKey,
			HashSet<string> cellKeys)
		{
			for (int i = 0; i < node.ChildKeys.Count; i++)
			{
				string key = node.ChildKeys[i];

				if (nodeByKey.TryGetValue(key, out HlodProxyNode child))
					CollectSubtreeCellKeys(child, nodeByKey, cellKeys);
				else
					cellKeys.Add(key);
			}
		}

		private static void ExpandVerticalSpan(
			HlodProxyNode node,
			WorldSliceResult slice,
			IReadOnlyList<RendererSliceInfo> renderers,
			Dictionary<string, HlodProxyNode> nodeByKey)
		{
			var cellKeys = new HashSet<string>(StringComparer.Ordinal);

			CollectSubtreeCellKeys(node, nodeByKey, cellKeys);

			float minY = float.MaxValue;
			float maxY = float.MinValue;

			bool any = false;

			for (int c = 0; c < slice.Cells.Count; c++)
			{
				WorldSliceCell cell = slice.Cells[c];

				if (!cellKeys.Contains(cell.Key))
					continue;

				for (int i = 0; i < cell.ItemIndices.Count; i++)
				{
					AABB3 bounds = renderers[cell.ItemIndices[i]].WorldBounds;

					minY = System.Math.Min(minY, bounds.Min.Y);
					maxY = System.Math.Max(maxY, bounds.Max.Y);

					any = true;
				}
			}

			if (!any)
				return;

			// Cover the full Y-range of the node's subtree content while
			// KEEPING the tile's XZ footprint and axis span (parent tiles
			// must remain the union of their children for the validator's
			// level check to see them as a legitimate pyramid).
			AABB3 tile = node.Bounds;

			float centerY = (minY + maxY) * 0.5f;

			float spanY = tile.Size.Y;

			if (maxY - minY > spanY)
				spanY = maxY - minY;

			node.Bounds = new AABB3(
				new System.Numerics.Vector3(
					tile.Min.X, centerY - spanY * 0.5f, tile.Min.Z),
				new System.Numerics.Vector3(
					tile.Max.X, centerY + spanY * 0.5f, tile.Max.Z));
		}
	}
}
