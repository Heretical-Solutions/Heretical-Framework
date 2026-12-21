using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// HLOD proxy bake configuration (spec §6 HlodProxyBaker).
	/// </summary>
	public sealed class HlodProxyBakeSettings
	{
		/// <summary>
		/// Refusal rule (spec §6): a proxy whose triangle count exceeds its
		/// children's aggregate triangle count × this factor is REFUSED —
		/// the children keep streaming at full detail.
		/// </summary>
		public float MaxProxyToChildTriangleFactor = 1.0f;

		/// <summary>Pyramid tile key prefix ("{prefix}_L{level}_{x}_{z}").</summary>
		public string TilePrefix = "tile";

		/// <summary>Baked asset category for proxy payloads.</summary>
		public string ProxyCategory = "proxy";
	}

	/// <summary>
	/// One HLOD pyramid node: a parent tile over 2×2 child tiles (slice
	/// cells or deeper nodes), carrying the proxy decision and its cost
	/// bookkeeping.
	/// </summary>
	public sealed class HlodProxyNode
	{
		/// <summary>Tile key ("{prefix}_L{level}_{x}_{z}").</summary>
		public string Key;

		/// <summary>Pyramid level (slice cells are level 0).</summary>
		public int Level;

		/// <summary>Tile X coordinate at this level.</summary>
		public int TileX;

		/// <summary>Tile Z coordinate at this level.</summary>
		public int TileZ;

		/// <summary>World-space tile bounds (aligned to this level's tile size).</summary>
		public AABB3 Bounds;

		/// <summary>Direct children: slice cell keys or deeper node keys.</summary>
		public readonly List<string> ChildKeys = new List<string>(4);

		/// <summary>Aggregate full-detail triangle cost of the children (accepted proxies count at proxy cost).</summary>
		public long ChildTriangles;

		/// <summary>Aggregate full-detail vertex cost of the children.</summary>
		public long ChildVertices;

		/// <summary>Proposed proxy triangle count (measured post-merge or predicted).</summary>
		public int ProxyTriangles;

		/// <summary>Proposed proxy vertex count.</summary>
		public int ProxyVertices;

		/// <summary>True when the proxy passed the refusal rule.</summary>
		public bool Accepted;

		/// <summary>
		/// Parent cell key after rewiring: the nearest ACCEPTED ancestor, or
		/// null when none exists (the node/cell becomes a root).
		/// </summary>
		public string EffectiveParentKey;
	}

	/// <summary>
	/// Structured HLOD proxy bake report (spec §6 "reports delta vs.
	/// full-detail children").
	/// </summary>
	public sealed class HlodProxyReport
	{
		/// <summary>Pyramid nodes considered.</summary>
		public int NodesTotal;

		/// <summary>Nodes whose proxy was accepted.</summary>
		public int NodesAccepted;

		/// <summary>Nodes whose proxy was refused (children stream at full detail).</summary>
		public int NodesRefused;

		/// <summary>Per-node delta lines (accepted: savings; refused: reason).</summary>
		public readonly List<string> Lines = new List<string>();

		/// <summary>Formats the report as a multi-line human-readable summary.</summary>
		public override string ToString()
		{
			var builder = new System.Text.StringBuilder();

			builder.AppendLine(
				$"Pyramid nodes: {NodesTotal} · accepted: {NodesAccepted} · refused: {NodesRefused}");

			for (int i = 0; i < Lines.Count; i++)
				builder.AppendLine($"  {Lines[i]}");

			return builder.ToString();
		}
	}

	/// <summary>
	/// Engine-free HLOD proxy bake core (spec §6 HlodProxyBaker): builds
	/// the quadtree pyramid over the slice cells, evaluates the
	/// proxy-vs-children triangle refusal rule bottom-up, rewires the
	/// hierarchy around refused nodes, and produces the parent links and
	/// proxy manifest cells the <see cref="ManifestBakeCore"/> consumes.
	/// </summary>
	public static class HlodProxyBakeCore
	{
		/// <summary>Formats a pyramid tile key.</summary>
		public static string FormatTileKey(string prefix, int level, int x, int z)
		{
			return string.Concat(
				prefix,
				"_L",
				level.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_",
				x.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_",
				z.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}

		/// <summary>
		/// Builds the quadtree pyramid over the slice cells: parents span
		/// 2×2 same-level child tiles; single-child groups promote the child
		/// without creating a node. Output is appended to
		/// <paramref name="nodes"/> in ascending (level, key) order;
		/// <paramref name="parentByKey"/> receives the RAW parent link of
		/// every slice cell and node (before refusal rewiring).
		/// </summary>
		/// <returns>True when at least one pyramid node was created.</returns>
		public static bool BuildPyramid(
			IReadOnlyList<WorldSliceCell> sliceCells,
			in WorldSliceSettings sliceSettings,
			in HlodProxyBakeSettings settings,
			List<HlodProxyNode> nodes,
			Dictionary<string, string> parentByKey)
		{
			if (nodes == null)
				throw new ArgumentNullException(nameof(nodes));
			if (parentByKey == null)
				throw new ArgumentNullException(nameof(parentByKey));

			sliceSettings.Validate();

			// Frontier of groupable children: (key, level, tileX, tileZ).
			var current = new List<ChildRef>();

			if (sliceCells != null)
			{
				for (int i = 0; i < sliceCells.Count; i++)
				{
					WorldSliceCell cell = sliceCells[i];

					if (!WorldSliceCore.TryParseGridCellKey(
						cell.Key, out int level, out int x, out _, out int z))
					{
						// Non-grid (override-only) cells stay pyramid-less roots.
						continue;
					}

					current.Add(new ChildRef(cell.Key, level, x, z));
				}
			}

			while (true)
			{
				// Group by (parent level, parent tile coords).
				var groups = new Dictionary<long, List<ChildRef>>();

				for (int i = 0; i < current.Count; i++)
				{
					ChildRef child = current[i];

					long groupKey = GroupId(
						child.Level + 1,
						FloorDiv2(child.TileX),
						FloorDiv2(child.TileZ));

					if (!groups.TryGetValue(groupKey, out List<ChildRef> group))
					{
						group = new List<ChildRef>();

						groups.Add(groupKey, group);
					}

					group.Add(child);
				}

				if (groups.Count == 0)
					return nodes.Count > 0;

				var next = new List<ChildRef>();

				bool anyGroup = false;

				foreach (KeyValuePair<long, List<ChildRef>> pair in groups)
				{
					List<ChildRef> group = pair.Value;

					int parentLevel = group[0].Level + 1;

					int ptx = FloorDiv2(group[0].TileX);
					int ptz = FloorDiv2(group[0].TileZ);

					if (group.Count == 1)
					{
						// Single child: promote without a proxy node.
						next.Add(group[0]);

						continue;
					}

					anyGroup = true;

					var node = new HlodProxyNode
					{
						Key = FormatTileKey(settings.TilePrefix, parentLevel, ptx, ptz),
						Level = parentLevel,
						TileX = ptx,
						TileZ = ptz,
						Bounds = TileBounds(
							in sliceSettings, parentLevel, ptx, ptz),
					};

					group.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

					for (int c = 0; c < group.Count; c++)
					{
						node.ChildKeys.Add(group[c].Key);

						parentByKey[group[c].Key] = node.Key;
					}

					nodes.Add(node);

					next.Add(new ChildRef(node.Key, node.Level, node.TileX, node.TileZ));
				}

				if (!anyGroup)
					return nodes.Count > 0;

				current = next;
			}
		}

		/// <summary>
		/// Evaluates the refusal rule over the pyramid, BOTTOM-UP (deepest
		/// nodes first — nodes are processed in ASCENDING (level, key)
		/// order, so a parent always sees the children's EFFECTIVE cost): a
		/// node's children cost is the aggregate of slice-cell costs (full
		/// detail) and deeper node costs (proxy cost when accepted,
		/// full-detail aggregate when refused — refused proxies hand their
		/// children's cost upward). The proxy is accepted when its triangle
		/// count does not exceed floor(children ×
		/// <see cref="HlodProxyBakeSettings.MaxProxyToChildTriangleFactor"/>).
		/// </summary>
		/// <param name="sliceCostOf">
		/// Full-detail (triangles, vertices) of a slice cell by key.
		/// </param>
		/// <param name="proxyCostOf">
		/// Proposed proxy (triangles, vertices) for a node — measured from
		/// the baked mesh on the Unity side, predicted in tests.
		/// </param>
		public static HlodProxyReport Evaluate(
			List<HlodProxyNode> nodes,
			Func<string, ValueTuple<long, long>> sliceCostOf,
			Func<HlodProxyNode, ValueTuple<int, int>> proxyCostOf,
			in HlodProxyBakeSettings settings)
		{
			if (nodes == null)
				throw new ArgumentNullException(nameof(nodes));
			if (sliceCostOf == null)
				throw new ArgumentNullException(nameof(sliceCostOf));
			if (proxyCostOf == null)
				throw new ArgumentNullException(nameof(proxyCostOf));

			var report = new HlodProxyReport { NodesTotal = nodes.Count };

			var nodeByKey = new Dictionary<string, HlodProxyNode>(
				StringComparer.Ordinal);

			for (int i = 0; i < nodes.Count; i++)
				nodeByKey[nodes[i].Key] = nodes[i];

			// Ascending level: children are decided before their parents,
			// so a parent sees the children's EFFECTIVE cost (accepted
			// proxies count at proxy cost; refused ones hand their
			// full-detail aggregate upward).
			var ordered = new List<HlodProxyNode>(nodes);

			ordered.Sort(
				(a, b) =>
				{
					int byLevel = a.Level.CompareTo(b.Level);

					return byLevel != 0
						? byLevel
						: string.CompareOrdinal(a.Key, b.Key);
				});

			for (int i = 0; i < ordered.Count; i++)
			{
				HlodProxyNode node = ordered[i];

				long childTriangles = 0;
				long childVertices = 0;

				for (int c = 0; c < node.ChildKeys.Count; c++)
				{
					string childKey = node.ChildKeys[c];

					if (nodeByKey.TryGetValue(childKey, out HlodProxyNode childNode))
					{
						if (childNode.Accepted)
						{
							childTriangles += childNode.ProxyTriangles;
							childVertices += childNode.ProxyVertices;
						}
						else
						{
							childTriangles += childNode.ChildTriangles;
							childVertices += childNode.ChildVertices;
						}
					}
					else
					{
						(long tris, long verts) = sliceCostOf(childKey);

						childTriangles += tris;
						childVertices += verts;
					}
				}

				node.ChildTriangles = childTriangles;
				node.ChildVertices = childVertices;

				(int proxyTris, int proxyVerts) = proxyCostOf(node);

				node.ProxyTriangles = proxyTris;
				node.ProxyVertices = proxyVerts;

				long budget = (long)System.Math.Floor(
					childTriangles * (double)settings.MaxProxyToChildTriangleFactor);

				node.Accepted = proxyTris <= budget;

				if (node.Accepted)
				{
					report.NodesAccepted++;

					report.Lines.Add(
						$"ACCEPT {node.Key}: proxy {proxyTris} tris vs children {childTriangles} tris ({DeltaPercent(childTriangles, proxyTris)})");
				}
				else
				{
					report.NodesRefused++;

					report.Lines.Add(
						$"REFUSE {node.Key}: proxy {proxyTris} tris exceeds children {childTriangles} × {settings.MaxProxyToChildTriangleFactor:F2} ({budget}) — children keep full detail");
				}
			}

			return report;
		}

		/// <summary>
		/// Rewires the hierarchy around refused nodes: computes every node's
		/// <see cref="HlodProxyNode.EffectiveParentKey"/> (nearest accepted
		/// ancestor; nodes are resolved ROOTS-FIRST so a refused parent's
		/// resolution is always ready) and the effective parent of every
		/// SLICE CELL. Accepted nodes are appended to
		/// <paramref name="emitted"/>.
		/// </summary>
		public static void ResolveHierarchy(
			List<HlodProxyNode> nodes,
			IReadOnlyDictionary<string, string> parentByKey,
			Dictionary<string, string> effectiveParentByCellKey,
			List<HlodProxyNode> emitted)
		{
			if (nodes == null)
				throw new ArgumentNullException(nameof(nodes));
			if (parentByKey == null)
				throw new ArgumentNullException(nameof(parentByKey));
			if (effectiveParentByCellKey == null)
				throw new ArgumentNullException(nameof(effectiveParentByCellKey));
			if (emitted == null)
				throw new ArgumentNullException(nameof(emitted));

			var nodeByKey = new Dictionary<string, HlodProxyNode>(
				StringComparer.Ordinal);

			for (int i = 0; i < nodes.Count; i++)
				nodeByKey[nodes[i].Key] = nodes[i];

			// DESCENDING level: a node's effective parent resolution depends
			// on its parent's (higher-level) EffectiveParentKey — roots are
			// resolved first, then their descendants.
			var ordered = new List<HlodProxyNode>(nodes);

			ordered.Sort(
				(a, b) =>
				{
					int byLevel = b.Level.CompareTo(a.Level);

					return byLevel != 0
						? byLevel
						: string.CompareOrdinal(a.Key, b.Key);
				});

			for (int i = 0; i < ordered.Count; i++)
			{
				HlodProxyNode node = ordered[i];

				node.EffectiveParentKey = ResolveEffectiveParent(
					node.Key, parentByKey, nodeByKey);

				if (node.Accepted)
					emitted.Add(node);
			}

			// Slice cells (and any key that is not a pyramid node) resolve
			// through the same walk.
			foreach (KeyValuePair<string, string> pair in parentByKey)
			{
				if (nodeByKey.ContainsKey(pair.Key))
					continue;

				effectiveParentByCellKey[pair.Key] = ResolveEffectiveParent(
					pair.Key, parentByKey, nodeByKey);
			}
		}

		/// <summary>
		/// Builds the manifest bake cells for the emitted (accepted) proxy
		/// nodes: one Proxy-role asset per cell, estimates from the measured
		/// proxy vertex/triangle counts.
		/// </summary>
		public static List<ManifestBakeCell> BuildProxyBakeCells(
			List<HlodProxyNode> emitted,
			in HlodProxyBakeSettings settings)
		{
			var result = new List<ManifestBakeCell>(emitted.Count);

			for (int i = 0; i < emitted.Count; i++)
			{
				HlodProxyNode node = emitted[i];

				var assets = new[]
				{
					new ManifestBakeAsset(
						node.Key,
						StreamingAssetRole.Proxy,
						settings.ProxyCategory,
						in node.Bounds,
						node.ProxyVertices,
						node.ProxyTriangles),
				};

				result.Add(
					new ManifestBakeCell(
						node.Key,
						node.EffectiveParentKey,
						node.Level,
						in node.Bounds,
						assets,
						StreamingCellFlags.None));
			}

			return result;
		}

		/// <summary>
		/// Horizontal world bounds of a pyramid tile: 2^level × the level-0
		/// chunk size, aligned to the slice origin; the vertical extent is
		/// one chunk size at the origin's Y (the baker tightens the vertical
		/// span to the union of the node's content bounds at evaluation).
		/// </summary>
		public static AABB3 TileBounds(
			in WorldSliceSettings sliceSettings,
			int level,
			int tileX,
			int tileZ)
		{
			// Pyramid tiles GROW with level: 2^level × chunk size.
			float size = sliceSettings.ChunkSize * (1 << level);

			var min = new Vector3(
				sliceSettings.Origin.X + tileX * size,
				sliceSettings.Origin.Y,
				sliceSettings.Origin.Z + tileZ * size);

			// Inset the max edge like the grid cells (face-adjacent sibling
			// tiles must not intersect under the validator's inclusive
			// overlap test).
			float inset = sliceSettings.BoundsInset;

			float xEdge = size - inset;
			float zEdge = size - inset;
			float yEdge = sliceSettings.ChunkSize - inset;

			if (xEdge < size * 0.5f) xEdge = size * 0.5f;
			if (zEdge < size * 0.5f) zEdge = size * 0.5f;
			if (yEdge < sliceSettings.ChunkSize * 0.5f) yEdge = sliceSettings.ChunkSize * 0.5f;

			return new AABB3(
				min,
				new Vector3(
					min.X + xEdge,
					min.Y + yEdge,
					min.Z + zEdge));
		}

		/// <summary>
		/// Walks the raw parent chain upward through refused nodes to the
		/// nearest accepted ancestor (or null when none exists). Refused
		/// ancestors' <see cref="HlodProxyNode.EffectiveParentKey"/> values
		/// are already resolved (ascending-level evaluation order).
		/// </summary>
		private static string ResolveEffectiveParent(
			string key,
			IReadOnlyDictionary<string, string> parentByKey,
			Dictionary<string, HlodProxyNode> nodeByKey)
		{
			string current = key;

			int guard = 0;

			while (parentByKey.TryGetValue(current, out string parent))
			{
				if (!nodeByKey.TryGetValue(parent, out HlodProxyNode parentNode))
					return parent; // Direct non-node parent (defensive).

				if (parentNode.Accepted)
					return parent;

				// The refused parent's own resolution is final — reuse it.
				string resolved = parentNode.EffectiveParentKey;

				if (resolved == null)
					return null;

				if (!nodeByKey.TryGetValue(resolved, out HlodProxyNode resolvedNode))
					return resolved; // Non-node ancestor (defensive).

				if (resolvedNode.Accepted)
					return resolved;

				current = resolved;

				if (++guard > 4096)
					throw new InvalidOperationException(
						$"[HlodProxyBakeCore] Parent chain cycle at {key}");
			}

			return null;
		}

		private static string DeltaPercent(long children, long proxy)
		{
			if (children <= 0)
				return "n/a";

			float delta = 1f - (float)proxy / children;

			return (delta >= 0f ? "-" : "+")
				+ System.Math.Abs(delta * 100f).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)
				+ "%";
		}

		private static int FloorDiv2(int value)
		{
			return value >= 0 ? value / 2 : -((-value + 1) / 2);
		}

		private static long GroupId(int level, int x, int z)
		{
			return (((long)level & 0xFF) << 42)
				| (((long)x & 0x1FFFFF) << 21)
				| ((long)z & 0x1FFFFF);
		}

		private readonly struct ChildRef
		{
			public readonly string Key;

			public readonly int Level;

			public readonly int TileX;

			public readonly int TileZ;

			public ChildRef(string key, int level, int tileX, int tileZ)
			{
				Key = key;
				Level = level;
				TileX = tileX;
				TileZ = tileZ;
			}
		}
	}
}
