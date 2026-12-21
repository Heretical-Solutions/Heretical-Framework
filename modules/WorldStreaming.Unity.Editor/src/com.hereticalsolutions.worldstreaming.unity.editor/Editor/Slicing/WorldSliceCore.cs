using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// Slicer configuration (spec §6 WorldSlicer).
	/// </summary>
	public sealed class WorldSliceSettings
	{
		/// <summary>
		/// Level-0 chunk edge length in meters (the uniform grid mode slices
		/// the world into cubes of this size; quadtree mode uses it as the
		/// coarsest tile size).
		/// </summary>
		public float ChunkSize = 128f;

		/// <summary>World-space grid origin (cell minima align to it).</summary>
		public Vector3 Origin = Vector3.Zero;

		/// <summary>
		/// Quadtree-on-density: occupied level-0 tiles holding more than
		/// <see cref="MaxAssignmentsPerCell"/> item assignments are
		/// recursively subdivided into 4 XZ children (tile size halves per
		/// level) down to <see cref="MaxQuadtreeDepth"/>.
		/// </summary>
		public bool UseQuadtree;

		/// <summary>Assignment count per cell before a quadtree tile subdivides.</summary>
		public int MaxAssignmentsPerCell = 8;

		/// <summary>Maximum quadtree subdivision depth (level index, 0 = coarsest).</summary>
		public int MaxQuadtreeDepth = 4;

		/// <summary>
		/// Edge-touch shrink in meters: an item's max-edge cell index is
		/// computed at (max - tolerance), so items merely TOUCHING a cell
		/// boundary stay in the lower cell when the tolerance is positive.
		/// Default 0 = boundary touches count as membership on both sides
		/// (safe — nothing is ever orphaned by a hairline).
		/// </summary>
		public float BoundaryTolerance;

		/// <summary>
		/// Baked cell bounds inset in meters (default 1 mm): the max edge of
		/// every grid cell's BAKED bounds is pulled in by this amount so
		/// face-adjacent sibling tiles never intersect under the inclusive
		/// AABB test (<see cref="AABB3.Intersects"/> treats touching faces as
		/// overlap) and the manifest validator's duplicate-coverage check
		/// stays clean. Membership is computed independently from the grid
		/// indices and is unaffected.
		/// </summary>
		public float BoundsInset = 0.001f;

		/// <summary>
		/// Cell key prefix. Must not contain '_' (the key format is
		/// "{prefix}_L{level}_{x}_{y}_{z}" and parsing splits on '_').
		/// </summary>
		public string GridPrefix = "cell";

		/// <summary>
		/// Validates the settings; throws <see cref="ArgumentException"/> on
		/// unusable values.
		/// </summary>
		public void Validate()
		{
			if (!(ChunkSize > 0f)
				|| float.IsNaN(ChunkSize)
				|| float.IsInfinity(ChunkSize))
			{
				throw new ArgumentException(
					$"[WorldSliceSettings] ChunkSize must be positive and finite (is {ChunkSize})");
			}

			if (MaxAssignmentsPerCell < 1)
				throw new ArgumentException(
					"[WorldSliceSettings] MaxAssignmentsPerCell must be >= 1");

			if (MaxQuadtreeDepth < 0 || MaxQuadtreeDepth > 10)
				throw new ArgumentException(
					"[WorldSliceSettings] MaxQuadtreeDepth must be in [0, 10]");

			if (BoundaryTolerance < 0f)
				throw new ArgumentException(
					"[WorldSliceSettings] BoundaryTolerance must be >= 0");

			if (string.IsNullOrEmpty(GridPrefix) || GridPrefix.IndexOf('_') >= 0)
				throw new ArgumentException(
					"[WorldSliceSettings] GridPrefix must be non-empty and contain no '_'");
		}
	}

	/// <summary>
	/// One item fed to the slicer: a renderable object's key, its TRUE world
	/// AABB (rotation already accounted for by the producer — renderer.bounds
	/// on the Unity side, spec §2.1) and its authoring override, if any.
	/// </summary>
	public readonly struct WorldSliceItem
	{
		/// <summary>Stable content key of the item.</summary>
		public readonly string ContentKey;

		/// <summary>True world-space axis-aligned bounds of the item.</summary>
		public readonly AABB3 WorldBounds;

		/// <summary>True when <see cref="OverrideCellKeys"/> is authoritative.</summary>
		public readonly bool HasOverride;

		/// <summary>Manual cell membership (replaces bounds membership when set).</summary>
		public readonly string[] OverrideCellKeys;

		/// <summary>Cell flags this item applies to the cells it lands in.</summary>
		public readonly StreamingCellFlags CellFlags;

		public WorldSliceItem(
			string contentKey,
			in AABB3 worldBounds,
			bool hasOverride,
			string[] overrideCellKeys,
			StreamingCellFlags cellFlags)
		{
			ContentKey = contentKey;
			WorldBounds = worldBounds;
			HasOverride = hasOverride;
			OverrideCellKeys = overrideCellKeys;
			CellFlags = cellFlags;
		}
	}

	/// <summary>
	/// One produced cell: key, grid-aligned bounds, the items assigned to it
	/// and the aggregated authoring flags.
	/// </summary>
	public sealed class WorldSliceCell
	{
		/// <summary>Cell key ("{prefix}_L{level}_{x}_{y}_{z}" or a manual override key).</summary>
		public string Key;

		/// <summary>Grid coordinates (meaningless for override-only cells).</summary>
		public int Level;

		public int X;

		public int Y;

		public int Z;

		/// <summary>World-space cell bounds.</summary>
		public AABB3 Bounds;

		/// <summary>Indices into the item array passed to the slice.</summary>
		public readonly List<int> ItemIndices = new List<int>();

		/// <summary>OR of the assigned items' authoring flags.</summary>
		public StreamingCellFlags Flags;
	}

	/// <summary>
	/// Outcome of one slice run: the cells (sorted by key) plus coverage
	/// statistics.
	/// </summary>
	public sealed class WorldSliceResult
	{
		/// <summary>Produced cells, sorted by key (deterministic).</summary>
		public readonly List<WorldSliceCell> Cells = new List<WorldSliceCell>();

		/// <summary>Items fed to the slice.</summary>
		public int ItemCount;

		/// <summary>Items carrying a manual override.</summary>
		public int OverriddenItemCount;

		/// <summary>Total item→cell assignments (multi-cell items counted per cell).</summary>
		public int AssignmentCount;
	}

	/// <summary>
	/// Engine-free slicer core (spec §6 WorldSlicer): assigns items to
	/// slice cells by their TRUE world AABB — an item belongs to EVERY cell
	/// its bounds intersect (multi-cell membership for wide and rotated
	/// assets, spec §2.1). Uniform-grid and quadtree-on-density modes,
	/// manual authoring override support. Writes assignments only; the
	/// world is never moved.
	/// </summary>
	public static class WorldSliceCore
	{
		/// <summary>Tile edge length at a subdivision level.</summary>
		public static float TileSizeAtLevel(float chunkSize, int level)
		{
			return chunkSize / (1 << level);
		}

		/// <summary>Formats a grid cell key.</summary>
		public static string FormatGridCellKey(
			string prefix,
			int level,
			int x,
			int y,
			int z)
		{
			return string.Concat(
				prefix,
				"_L",
				level.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_",
				x.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_",
				y.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_",
				z.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}

		/// <summary>
		/// Parses a grid cell key produced by <see cref="FormatGridCellKey"/>.
		/// Returns false for keys of any other shape (e.g. manual override
		/// keys that never went through the slicer).
		/// </summary>
		public static bool TryParseGridCellKey(
			string key,
			out int level,
			out int x,
			out int y,
			out int z)
		{
			level = x = y = z = 0;

			if (string.IsNullOrEmpty(key))
				return false;

			string[] parts = key.Split('_');

			if (parts.Length < 5)
				return false;

			string levelPart = parts[parts.Length - 4];

			if (levelPart.Length < 2 || levelPart[0] != 'L')
				return false;

			if (!int.TryParse(
				levelPart.Substring(1),
				System.Globalization.NumberStyles.Integer,
				System.Globalization.CultureInfo.InvariantCulture,
				out level))
			{
				return false;
			}

			if (!int.TryParse(parts[parts.Length - 3],
					System.Globalization.NumberStyles.Integer,
					System.Globalization.CultureInfo.InvariantCulture,
					out x)
				|| !int.TryParse(parts[parts.Length - 2],
					System.Globalization.NumberStyles.Integer,
					System.Globalization.CultureInfo.InvariantCulture,
					out y)
				|| !int.TryParse(parts[parts.Length - 1],
					System.Globalization.NumberStyles.Integer,
					System.Globalization.CultureInfo.InvariantCulture,
					out z))
			{
				return false;
			}

			return true;
		}

		/// <summary>
		/// Computes the BAKED world bounds of a grid cell: the grid-aligned
		/// tile with the max edge pulled in by
		/// <see cref="WorldSliceSettings.BoundsInset"/> (keeps face-adjacent
		/// siblings from intersecting under the validator's inclusive
		/// overlap test).
		/// </summary>
		public static AABB3 GridCellBounds(
			in WorldSliceSettings settings,
			int level,
			int x,
			int y,
			int z)
		{
			float tile = TileSizeAtLevel(settings.ChunkSize, level);

			var min = new Vector3(
				settings.Origin.X + x * tile,
				settings.Origin.Y + y * tile,
				settings.Origin.Z + z * tile);

			float maxEdge = tile - settings.BoundsInset;

			if (maxEdge < tile * 0.5f)
				maxEdge = tile * 0.5f;

			return new AABB3(min, min + new Vector3(maxEdge));
		}

		/// <summary>
		/// Appends the key of every level-0 cell the bounds intersect to
		/// <paramref name="destination"/> (not cleared). The membership rule
		/// is AABB intersection: an item whose bounds merely touch a cell
		/// face belongs to both cells unless
		/// <see cref="WorldSliceSettings.BoundaryTolerance"/> shrinks the
		/// max edge.
		/// </summary>
		public static void MembershipForBounds(
			in WorldSliceSettings settings,
			in AABB3 worldBounds,
			ICollection<string> destination)
		{
			settings.Validate();

			float tile = settings.ChunkSize;

			EnumerateCoords(
				in settings,
				in worldBounds,
				tile,
				out int x0, out int y0, out int z0,
				out int x1, out int y1, out int z1);

			for (int ix = x0; ix <= x1; ix++)
				for (int iy = y0; iy <= y1; iy++)
					for (int iz = z0; iz <= z1; iz++)
						destination.Add(
							FormatGridCellKey(settings.GridPrefix, 0, ix, iy, iz));
		}

		/// <summary>
		/// Appends the item's cell keys: its override list when present
		/// (spec §6 authoring override — REPLACES bounds membership),
		/// otherwise the level-0 bounds membership.
		/// </summary>
		public static void MembershipForItem(
			in WorldSliceSettings settings,
			in WorldSliceItem item,
			ICollection<string> destination)
		{
			if (item.HasOverride && item.OverrideCellKeys != null)
			{
				for (int i = 0; i < item.OverrideCellKeys.Length; i++)
				{
					string key = item.OverrideCellKeys[i];

					if (!string.IsNullOrEmpty(key))
						destination.Add(key);
				}

				return;
			}

			MembershipForBounds(in settings, in item.WorldBounds, destination);
		}

		/// <summary>
		/// Slices the items: uniform grid or quadtree-on-density, with
		/// manual overrides honored per item. Returns cells sorted by key.
		/// </summary>
		public static WorldSliceResult Slice(
			in WorldSliceSettings settings,
			IReadOnlyList<WorldSliceItem> items)
		{
			settings.Validate();

			var result = new WorldSliceResult();

			if (items == null)
				return result;

			result.ItemCount = items.Count;

			// ---- Pass 1: level-0 membership (override-aware).

			var byKey = new Dictionary<string, WorldSliceCell>(
				StringComparer.Ordinal);

			var itemScratch = new List<string>(8);

			for (int i = 0; i < items.Count; i++)
			{
				WorldSliceItem item = items[i];

				if (item.HasOverride && item.OverrideCellKeys != null
					&& item.OverrideCellKeys.Length > 0)
				{
					result.OverriddenItemCount++;
				}

				itemScratch.Clear();

				MembershipForItem(in settings, in item, itemScratch);

				for (int k = 0; k < itemScratch.Count; k++)
				{
					string key = itemScratch[k];

					if (!byKey.TryGetValue(key, out WorldSliceCell cell))
					{
						cell = new WorldSliceCell { Key = key };

						if (TryParseGridCellKey(key, out int level, out int x, out int y, out int z))
						{
							cell.Level = level;
							cell.X = x;
							cell.Y = y;
							cell.Z = z;
							cell.Bounds = GridCellBounds(in settings, level, x, y, z);
						}
						else
						{
							// Override-only cell with a non-grid key: size it
							// around the item so the manifest still carries a
							// meaningful region.
							cell.Bounds = item.WorldBounds;
						}

						byKey.Add(key, cell);
					}

					if (!cell.ItemIndices.Contains(i))
					{
						cell.ItemIndices.Add(i);

						result.AssignmentCount++;
					}

					cell.Flags |= item.CellFlags;
				}
			}

			// ---- Pass 2 (quadtree): subdivide over-dense level-0 grid tiles.

			if (settings.UseQuadtree)
			{
				var roots = new List<WorldSliceCell>(byKey.Values);

				for (int c = 0; c < roots.Count; c++)
				{
					WorldSliceCell cell = roots[c];

					// Only slicer-generated level-0 tiles subdivide —
					// override cells keep their explicit membership.
					if (cell.Level != 0
						|| !TryParseGridCellKey(cell.Key, out _, out _, out _, out _))
					{
						continue;
					}

					if (cell.ItemIndices.Count <= settings.MaxAssignmentsPerCell)
						continue;

					byKey.Remove(cell.Key);

					Subdivide(
						in settings,
						items,
						cell,
						byKey,
						result);
				}
			}

			// ---- Deterministic output.

			result.Cells.AddRange(byKey.Values);

			result.Cells.Sort(
				(a, b) => string.CompareOrdinal(a.Key, b.Key));

			return result;
		}

		/// <summary>
		/// Recomputes the aggregate flags of one cell from its items
		/// (post-subdivision bookkeeping).
		/// </summary>
		private static StreamingCellFlags AggregateFlags(
			IReadOnlyList<WorldSliceItem> items,
			List<int> indices)
		{
			StreamingCellFlags flags = StreamingCellFlags.None;

			for (int i = 0; i < indices.Count; i++)
				flags |= items[indices[i]].CellFlags;

			return flags;
		}

		private static void Subdivide(
			in WorldSliceSettings settings,
			IReadOnlyList<WorldSliceItem> items,
			WorldSliceCell parent,
			Dictionary<string, WorldSliceCell> byKey,
			WorldSliceResult result)
		{
			// Frontier of (level, x, z) buckets to inspect; each entry is a
			// cell key whose membership exceeds the density cap.
			var frontier = new List<WorldSliceCell> { parent };

			while (frontier.Count > 0)
			{
				WorldSliceCell current = frontier[frontier.Count - 1];

				frontier.RemoveAt(frontier.Count - 1);

				int childLevel = current.Level + 1;

				if (childLevel > settings.MaxQuadtreeDepth)
				{
					// Depth cap: keep the tile as-is.
					byKey.Add(current.Key, current);

					continue;
				}

				float childTile = TileSizeAtLevel(settings.ChunkSize, childLevel);

				// Bucket the tile's items into child coords.
				var childBuckets = new Dictionary<long, WorldSliceCell>();

				for (int i = 0; i < current.ItemIndices.Count; i++)
				{
					int itemIndex = current.ItemIndices[i];

					WorldSliceItem item = items[itemIndex];

					EnumerateCoords(
						in settings,
						in item.WorldBounds,
						childTile,
						out int x0, out int y0, out int z0,
						out int x1, out int y1, out int z1);

					for (int ix = x0; ix <= x1; ix++)
						for (int iy = y0; iy <= y1; iy++)
							for (int iz = z0; iz <= z1; iz++)
							{
								long bucket = BucketId(ix, iy, iz);

								if (!childBuckets.TryGetValue(bucket, out WorldSliceCell child))
								{
									child = new WorldSliceCell
									{
										Key = FormatGridCellKey(
											settings.GridPrefix, childLevel, ix, iy, iz),
										Level = childLevel,
										X = ix,
										Y = iy,
										Z = iz,
										Bounds = GridCellBounds(
											in settings, childLevel, ix, iy, iz),
									};

									childBuckets.Add(bucket, child);
								}

								if (!child.ItemIndices.Contains(itemIndex))
								{
									child.ItemIndices.Add(itemIndex);

									result.AssignmentCount++;
								}
							}
				}

				foreach (KeyValuePair<long, WorldSliceCell> pair in childBuckets)
				{
					WorldSliceCell child = pair.Value;

					child.Flags = AggregateFlags(items, child.ItemIndices);

					if (child.ItemIndices.Count > settings.MaxAssignmentsPerCell
						&& childLevel < settings.MaxQuadtreeDepth)
					{
						frontier.Add(child);
					}
					else
					{
						byKey.Add(child.Key, child);
					}
				}
			}
		}

		private static long BucketId(int x, int y, int z)
		{
			// Coordinates are tile indices; 21 bits each keeps ±1M tiles per
			// axis collision-free (far beyond any practical scene).
			return (((long)x & 0x1FFFFF) << 42)
				| (((long)y & 0x1FFFFF) << 21)
				| ((long)z & 0x1FFFFF);
		}

		/// <summary>
		/// Inclusive tile-index range covered by the bounds at the given
		/// tile size. The max edge is pulled in by the boundary tolerance
		/// so a pure face touch can be excluded.
		/// </summary>
		private static void EnumerateCoords(
			in WorldSliceSettings settings,
			in AABB3 bounds,
			float tile,
			out int x0, out int y0, out int z0,
			out int x1, out int y1, out int z1)
		{
			float tol = settings.BoundaryTolerance;

			x0 = TileIndex(bounds.Min.X - settings.Origin.X, tile);
			y0 = TileIndex(bounds.Min.Y - settings.Origin.Y, tile);
			z0 = TileIndex(bounds.Min.Z - settings.Origin.Z, tile);

			x1 = TileIndex(bounds.Max.X - tol - settings.Origin.X, tile);
			y1 = TileIndex(bounds.Max.Y - tol - settings.Origin.Y, tile);
			z1 = TileIndex(bounds.Max.Z - tol - settings.Origin.Z, tile);

			// Degenerate (zero-size after tolerance) bounds still land in
			// their min-edge tile.
			if (x1 < x0) x1 = x0;
			if (y1 < y0) y1 = y0;
			if (z1 < z0) z1 = z0;
		}

		private static int TileIndex(float coordinate, float tile)
		{
			double value = System.Math.Floor(coordinate / (double)tile);

			if (value > int.MaxValue)
				return int.MaxValue;

			if (value < int.MinValue)
				return int.MinValue;

			return (int)value;
		}
	}
}
