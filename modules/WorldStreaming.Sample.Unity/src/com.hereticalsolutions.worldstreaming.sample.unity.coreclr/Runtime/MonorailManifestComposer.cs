using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using HereticalSolutions.WorldStreaming;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Level stage step 2 — slice + manifest assembly (engine-free, so the
	/// editor menu item and the headless harness run the identical code
	/// path). Converts a <see cref="MonorailLevelPlan"/> into the full
	/// <see cref="StreamingCellDescriptor"/> set: a 3-level HLOD pyramid
	/// over the 32×32 chunk grid (16 m chunks → 32 m → 64 m tiles) with
	/// multi-cell membership per spec §2.1.
	/// </summary>
	/// <remarks>
	/// <para>Cell construction is direct (<see cref="StreamingManifestBuilder"/>),
	/// not <c>ManifestBakeCore.BuildManifest</c>: the core baker deduplicates
	/// asset entries BY KEY within a cell, which is correct for its
	/// scene-renderer inputs (one renderer list entry per prefab asset) but
	/// wrong here — a coarse tile legitimately contains several placements
	/// of the same variant product (e.g. 4× house_a in one 64 m tile), each
	/// an independent instance with its own world bounds. The composer
	/// therefore builds the descriptor arrays itself and still reuses the
	/// builder's interning, the validator and the serializer.</para>
	///
	/// <para>Per-level content: every placement is emitted at EVERY pyramid
	/// level with that level's LOD product (<c>&lt;variant&gt;.lod&lt;level&gt;</c>),
	/// so a promoted parent tile is a full (coarser) representation of its
	/// region — including the landmarks, which therefore read from across
	/// the city and stay correct up close.</para>
	///
	/// <para>Cell bounds: XZ tiles from the slice settings (chunk-aligned,
	/// <see cref="MonorailSliceSettings.BoundsInset"/> pulled in so
	/// face-adjacent siblings never intersect under the inclusive AABB
	/// test); the vertical extent is the level-wide content band
	/// (<see cref="CellVerticalMin"/>…<see cref="CellVerticalMax"/> — the
	/// 30 m landmark tower plus headroom), NOT the per-tile cube, so the
	/// region index sees the tower's full height.</para>
	/// </remarks>
	public static class MonorailManifestComposer
	{
		/// <summary>HLOD pyramid depth (16 m leaves, 32 m, 64 m root tiles).</summary>
		public const int PyramidLevels = 3;

		/// <summary>Bottom of every cell's vertical band (roads dip to -0.02).</summary>
		public const float CellVerticalMin = -1f;

		/// <summary>Top of every cell's vertical band (30 m tower + headroom).</summary>
		public const float CellVerticalMax = 40f;

		/// <summary>Boundary-touch shrink for max-edge chunk indexing (see slicer).</summary>
		private const float BoundaryTolerance = 1e-4f;

		/// <summary>Resolves the baked mesh-product content key of one variant/LOD.</summary>
		public delegate string ProductKeyResolver(string variant, int lodLevel);

		/// <summary>Resolves the baked mesh-product vertex/triangle counts of one variant/LOD.</summary>
		public delegate void ProductStatsResolver(
			string variant,
			int lodLevel,
			out int vertexCount,
			out int triangleCount);

		/// <summary>
		/// Composes the full manifest. Deterministic: cells are interned in
		/// (level, x, z) row-major order, assets appended in plan order per
		/// cell.
		/// </summary>
		public static StreamingManifest Compose(
			MonorailLevelPlan plan,
			ProductKeyResolver keyFor,
			ProductStatsResolver statsFor)
		{
			if (plan == null)
				throw new ArgumentNullException(nameof(plan));

			if (keyFor == null)
				throw new ArgumentNullException(nameof(keyFor));

			if (statsFor == null)
				throw new ArgumentNullException(nameof(statsFor));

			MonorailSliceSettings settings = plan.SliceSettings;

			float chunk = settings.ChunkSize;

			Vector3 origin = settings.Origin;

			// ---- assign placements to cells per level ----

			// buckets[level] -> (x << 16 | z) -> assets
			var buckets = new Dictionary<long, List<StreamingAssetEntry>>[PyramidLevels];

			for (int level = 0; level < PyramidLevels; level++)
				buckets[level] = new Dictionary<long, List<StreamingAssetEntry>>();

			MonorailPlacement[] placements = plan.Placements;

			for (int level = 0; level < PyramidLevels; level++)
			{
				float tile = chunk * (1 << level);

				int gridChunks = MonorailLevelLayout.GridChunks >> level;

				for (int p = 0; p < placements.Length; p++)
				{
					MonorailPlacement placement = placements[p];

					int minX = CellIndex(placement.WorldBounds.Min.X, origin.X, tile);
					int minZ = CellIndex(placement.WorldBounds.Min.Z, origin.Z, tile);

					int maxX = CellIndex(
						placement.WorldBounds.Max.X - BoundaryTolerance,
						origin.X,
						tile);

					int maxZ = CellIndex(
						placement.WorldBounds.Max.Z - BoundaryTolerance,
						origin.Z,
						tile);

					minX = ClampIndex(minX, gridChunks);
					maxX = ClampIndex(maxX, gridChunks);
					minZ = ClampIndex(minZ, gridChunks);
					maxZ = ClampIndex(maxZ, gridChunks);

					statsFor(
						placement.Variant,
						level,
						out int vertexCount,
						out int triangleCount);

					long estimatedBytes = EstimateBytes(vertexCount, triangleCount);

					string key = keyFor(placement.Variant, level);

					for (int x = minX; x <= maxX; x++)
					{
						for (int z = minZ; z <= maxZ; z++)
						{
							long bucketKey = ((long)x << 32) | (uint)z;

							List<StreamingAssetEntry> list;

							if (!buckets[level].TryGetValue(bucketKey, out list))
							{
								list = new List<StreamingAssetEntry>();
								buckets[level].Add(bucketKey, list);
							}

							list.Add(new StreamingAssetEntry(
								key,
								"geometry",
								StreamingAssetRole.Geometry,
								estimatedBytes,
								in placement.WorldBounds));
						}
					}
				}
			}

			// ---- build descriptors (builder interning keeps ids deterministic) ----

			var builder = new StreamingManifestBuilder();

			for (int level = 0; level < PyramidLevels; level++)
			{
				float tile = chunk * (1 << level);

				int gridChunks = MonorailLevelLayout.GridChunks >> level;

				float inset = settings.BoundsInset;

				for (int x = 0; x < gridChunks; x++)
				{
					for (int z = 0; z < gridChunks; z++)
					{
						string cellKey = settings.FormatCellKey(level, x, z);

						string parentKey = level + 1 < PyramidLevels
							? settings.FormatCellKey(level + 1, x >> 1, z >> 1)
							: null;

						var min = new Vector3(
							origin.X + x * tile,
							CellVerticalMin,
							origin.Z + z * tile);

						float edge = tile - inset;

						var bounds = new AABB3(
							min,
							min + new Vector3(edge, CellVerticalMax - CellVerticalMin, edge));

						long bucketKey = ((long)x << 32) | (uint)z;

						List<StreamingAssetEntry> assets;

						StreamingAssetEntry[] assetArray =
							buckets[level].TryGetValue(bucketKey, out assets)
								? assets.ToArray()
								: Array.Empty<StreamingAssetEntry>();

						long cellBytes = 0;

						for (int a = 0; a < assetArray.Length; a++)
							cellBytes += assetArray[a].EstimatedBytes;

						Vector3 size = bounds.Size;

						float screenError = 0.5f * size.Length();

						builder.Add(
							cellKey,
							parentKey,
							level,
							in bounds,
							screenError,
							cellBytes,
							assetArray,
							StreamingCellFlags.None);
					}
				}
			}

			return builder.Build();
		}

		/// <summary>
		/// Builds, validates and serializes the manifest. Returns the
		/// canonical JSON; <paramref name="report"/> receives the validator
		/// outcome (the bake refuses to emit on errors — the serializer
		/// would reject the round-trip anyway).
		/// </summary>
		public static string BakeToJson(
			MonorailLevelPlan plan,
			ProductKeyResolver keyFor,
			ProductStatsResolver statsFor,
			out ManifestValidationResult report)
		{
			StreamingManifest manifest = Compose(plan, keyFor, statsFor);

			report = StreamingManifestValidator.Validate(manifest);

			return StreamingManifestSerializer.Serialize(manifest);
		}

		/// <summary>
		/// The per-asset byte estimate heuristic (vertex + index cost,
		/// whole-kilobyte rounded) — kept in lockstep with
		/// <c>ManifestBakeCore.EstimateAssetBytes</c> (56 B/vertex, 4 B/index).
		/// </summary>
		public static long EstimateBytes(int vertexCount, int triangleCount)
		{
			long vertices = vertexCount < 0 ? 0 : vertexCount;

			long indices = triangleCount < 0 ? 0 : (long)triangleCount * 3L;

			long bytes = vertices * 56L + indices * 4L;

			return (bytes + 1023L) / 1024L * 1024L;
		}

		private static int CellIndex(float coordinate, float origin, float tile)
		{
			return (int)Math.Floor((coordinate - origin) / tile);
		}

		private static int ClampIndex(int index, int gridChunks)
		{
			if (index < 0)
				return 0;

			if (index > gridChunks - 1)
				return gridChunks - 1;

			return index;
		}
	}
}
