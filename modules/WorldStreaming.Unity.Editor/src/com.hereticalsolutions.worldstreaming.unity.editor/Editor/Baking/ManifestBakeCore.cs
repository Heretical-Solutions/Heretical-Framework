using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// One content payload assigned to a slice cell (engine-free view of a
	/// renderer): key, role, bounds and the cost metrics the bake estimate
	/// is derived from.
	/// </summary>
	public readonly struct ManifestBakeAsset
	{
		/// <summary>Stable content key (loader-resolution key).</summary>
		public readonly string Key;

		/// <summary>Baked asset role (Geometry for scene content).</summary>
		public readonly StreamingAssetRole Role;

		/// <summary>Baked asset category ("geometry", "proxy", …).</summary>
		public readonly string Category;

		/// <summary>True world-space AABB of the payload (spec §2.1).</summary>
		public readonly AABB3 WorldBounds;

		/// <summary>Mesh vertex count (0 for non-mesh payloads).</summary>
		public readonly int VertexCount;

		/// <summary>Mesh triangle count (0 for non-mesh payloads).</summary>
		public readonly int TriangleCount;

		public ManifestBakeAsset(
			string key,
			StreamingAssetRole role,
			string category,
			in AABB3 worldBounds,
			int vertexCount,
			int triangleCount)
		{
			Key = key;
			Role = role;
			Category = category;
			WorldBounds = worldBounds;
			VertexCount = vertexCount;
			TriangleCount = triangleCount;
		}
	}

	/// <summary>
	/// One cell handed to the manifest bake: identity, hierarchy link, the
	/// assets that landed in it and the aggregated flags.
	/// </summary>
	public readonly struct ManifestBakeCell
	{
		/// <summary>Cell key (interned into the cell id).</summary>
		public readonly string Key;

		/// <summary>Parent cell key, or null for roots.</summary>
		public readonly string ParentKey;

		/// <summary>LOD level (0 = full-detail layer).</summary>
		public readonly int LodLevel;

		/// <summary>World-space cell bounds.</summary>
		public readonly AABB3 Bounds;

		/// <summary>Assets assigned to the cell (never null).</summary>
		public readonly ManifestBakeAsset[] Assets;

		/// <summary>Baked cell flags (spec §4.6).</summary>
		public readonly StreamingCellFlags Flags;

		public ManifestBakeCell(
			string key,
			string parentKey,
			int lodLevel,
			in AABB3 bounds,
			ManifestBakeAsset[] assets,
			StreamingCellFlags flags)
		{
			Key = key;
			ParentKey = parentKey;
			LodLevel = lodLevel;
			Bounds = bounds;
			Assets = assets ?? Array.Empty<ManifestBakeAsset>();
			Flags = flags;
		}
	}

	/// <summary>
	/// Structured result of the editor bake report (spec §6 "bake report:
	/// duplicate coverage, orphan cells, empty cells, estimate sanity,
	/// wide-asset hints").
	/// </summary>
	public sealed class ManifestBakeReport
	{
		/// <summary>Cells in the baked manifest.</summary>
		public int CellCount;

		/// <summary>Total asset entries across all cells (multi-cell assets counted per cell).</summary>
		public int AssetEntryCount;

		/// <summary>Distinct asset keys.</summary>
		public int DistinctAssetCount;

		/// <summary>Total estimated bytes.</summary>
		public long TotalEstimatedBytes;

		/// <summary>Validator issues (warnings + errors).</summary>
		public IReadOnlyList<ManifestIssue> Issues = Array.Empty<ManifestIssue>();

		/// <summary>True when the manifest passed validation without errors.</summary>
		public bool IsValid;

		/// <summary>
		/// Asset keys whose world AABB's largest horizontal extent exceeds
		/// <see cref="WideAssetFactor"/> × the bake's level-0 tile size —
		/// "fat-AABB" review hints (spec §2.1). Human-readable lines.
		/// </summary>
		public readonly List<string> WideAssetHints = new List<string>();

		/// <summary>
		/// The factor a level-0 tile size was multiplied with to flag wide
		/// assets (report context).
		/// </summary>
		public float WideAssetFactor;

		/// <summary>Number of Error-severity issues.</summary>
		public int ErrorCount
		{
			get
			{
				int count = 0;

				for (int i = 0; i < Issues.Count; i++)
					if (Issues[i].Severity == ManifestIssueSeverity.Error)
						count++;

				return count;
			}
		}

		/// <summary>Number of Warning-severity issues.</summary>
		public int WarningCount
		{
			get
			{
				int count = 0;

				for (int i = 0; i < Issues.Count; i++)
					if (Issues[i].Severity == ManifestIssueSeverity.Warning)
						count++;

				return count;
			}
		}

		/// <summary>Formats the report as a multi-line human-readable summary.</summary>
		public override string ToString()
		{
			var builder = new System.Text.StringBuilder();

			builder.AppendLine(
				$"Cells: {CellCount} · asset entries: {AssetEntryCount} ({DistinctAssetCount} distinct) · estimated: {TotalEstimatedBytes / (1024f * 1024f):F2} MB");

			builder.AppendLine(
				$"Validation: {(IsValid ? "VALID" : "INVALID")} — {ErrorCount} errors, {WarningCount} warnings");

			for (int i = 0; i < Issues.Count; i++)
				builder.AppendLine($"  {Issues[i]}");

			if (WideAssetHints.Count > 0)
			{
				builder.AppendLine(
					$"Wide-asset hints ({WideAssetHints.Count}, > {WideAssetFactor:F1}× tile):");

				for (int i = 0; i < WideAssetHints.Count; i++)
					builder.AppendLine($"  {WideAssetHints[i]}");
			}

			return builder.ToString();
		}
	}

	/// <summary>
	/// Engine-free manifest bake core (spec §6 ManifestBaker): converts
	/// slice assignments into <see cref="StreamingCellDescriptor"/>s, builds
	/// the manifest through the <see cref="StreamingManifestBuilder"/>,
	/// wires the <see cref="StreamingManifestValidator"/>, and produces the
	/// structured bake report.
	/// </summary>
	public static class ManifestBakeCore
	{
		/// <summary>
		/// Default per-vertex byte cost used by the estimate heuristic
		/// (position + normal + UV + tangent ≈ 56 B).
		/// </summary>
		public const int DefaultBytesPerVertex = 56;

		/// <summary>Default bytes per index (32-bit index buffer).</summary>
		public const int DefaultBytesPerIndex = 4;

		/// <summary>
		/// Estimates the baked byte cost of one asset: vertex + index cost,
		/// rounded up to whole kilobytes. Documented heuristic — estimates
		/// are sanity inputs for the memory governor, never measurements
		/// (the governor refines them against measured bytes at load).
		/// </summary>
		public static long EstimateAssetBytes(
			in ManifestBakeAsset asset,
			int bytesPerVertex = DefaultBytesPerVertex,
			int bytesPerIndex = DefaultBytesPerIndex)
		{
			long vertices = asset.VertexCount < 0 ? 0 : asset.VertexCount;

			long indices = asset.TriangleCount < 0 ? 0 : (long)asset.TriangleCount * 3L;

			long bytes = vertices * bytesPerVertex + indices * bytesPerIndex;

			// Whole-kilobyte rounding keeps tiny payloads non-zero.
			return (bytes + 1023L) / 1024L * 1024L;
		}

		/// <summary>
		/// Builds the manifest descriptor set from the bake cells: ids
		/// interned by key, assets deduplicated per cell and sorted
		/// deterministically, estimates summed from the asset heuristic,
		/// screen-error metric derived from the bounds half-diagonal.
		/// </summary>
		public static StreamingManifest BuildManifest(
			IReadOnlyList<ManifestBakeCell> cells)
		{
			var builder = new StreamingManifestBuilder();

			if (cells == null)
				return builder.Build();

			for (int i = 0; i < cells.Count; i++)
			{
				ManifestBakeCell cell = cells[i];

				StreamingAssetEntry[] entries = BuildEntries(in cell);

				long estimatedBytes = 0;

				for (int a = 0; a < entries.Length; a++)
					estimatedBytes += entries[a].EstimatedBytes;

				Vector3 size = cell.Bounds.Size;

				float screenError = 0.5f * size.Length();

				builder.Add(
					cell.Key,
					cell.ParentKey,
					cell.LodLevel,
					in cell.Bounds,
					screenError,
					estimatedBytes,
					entries,
					cell.Flags);
			}

			return builder.Build();
		}

		/// <summary>
		/// Full bake: build → validate → report (spec §6).
		/// </summary>
		/// <param name="cells">The bake cells.</param>
		/// <param name="wideAssetTileSize">
		/// Reference level-0 tile size for the wide-asset review hints
		/// (spec §2.1); 0 disables the hints.
		/// </param>
		/// <param name="wideAssetFactor">
		/// An asset whose largest horizontal extent exceeds
		/// <paramref name="wideAssetTileSize"/> × this factor gets a review
		/// hint.
		/// </param>
		public static StreamingManifest Bake(
			IReadOnlyList<ManifestBakeCell> cells,
			float wideAssetTileSize,
			float wideAssetFactor,
			out ManifestBakeReport report)
		{
			StreamingManifest manifest = BuildManifest(cells);

			report = BuildReport(
				manifest,
				wideAssetTileSize,
				wideAssetFactor);

			return manifest;
		}

		/// <summary>
		/// Validates the manifest and assembles the structured report
		/// (duplicate coverage, orphans, empty cells, estimate sanity come
		/// from <see cref="StreamingManifestValidator"/>; wide-asset hints
		/// are computed here per spec §2.1).
		/// </summary>
		public static ManifestBakeReport BuildReport(
			StreamingManifest manifest,
			float wideAssetTileSize,
			float wideAssetFactor)
		{
			if (manifest == null)
				throw new ArgumentNullException(nameof(manifest));

			ManifestValidationResult validation =
				StreamingManifestValidator.Validate(manifest);

			var report = new ManifestBakeReport
			{
				CellCount = manifest.CellCount,
				IsValid = validation.IsValid,
				Issues = validation.Issues,
				WideAssetFactor = wideAssetFactor,
			};

			var distinct = new HashSet<string>(StringComparer.Ordinal);

			float wideThreshold = wideAssetTileSize * wideAssetFactor;

			foreach (StreamingCellDescriptor cell in manifest.All)
			{
				report.TotalEstimatedBytes += cell.EstimatedBytes;

				if (cell.Assets == null)
					continue;

				for (int a = 0; a < cell.Assets.Length; a++)
				{
					StreamingAssetEntry asset = cell.Assets[a];

					report.AssetEntryCount++;

					if (!string.IsNullOrEmpty(asset.Key))
						distinct.Add(asset.Key);

					if (wideThreshold > 0f)
					{
						Vector3 size = asset.WorldBounds.Size;

						float horizontal = System.Math.Max(size.X, size.Z);

						if (horizontal > wideThreshold)
						{
							report.WideAssetHints.Add(
								$"{asset.Key}: span {horizontal:F1} m > {wideAssetFactor:F1}× tile ({wideAssetTileSize:F1} m) — in cell {cell.Id.Name}");
						}
					}
				}
			}

			report.DistinctAssetCount = distinct.Count;

			return report;
		}

		/// <summary>
		/// Builds the deduplicated, deterministically-ordered asset entries
		/// of one cell.
		/// </summary>
		private static StreamingAssetEntry[] BuildEntries(in ManifestBakeCell cell)
		{
			var byKey = new Dictionary<string, StreamingAssetEntry>(
				StringComparer.Ordinal);

			for (int i = 0; i < cell.Assets.Length; i++)
			{
				ManifestBakeAsset asset = cell.Assets[i];

				if (string.IsNullOrEmpty(asset.Key))
					continue;

				long bytes = EstimateAssetBytes(in asset);

				// First occurrence wins; duplicates within one cell are
				// legal (multi-renderer prefabs) and deduplicated.
				if (!byKey.ContainsKey(asset.Key))
				{
					byKey.Add(
						asset.Key,
						new StreamingAssetEntry(
							asset.Key,
							asset.Category ?? "geometry",
							asset.Role,
							bytes,
							in asset.WorldBounds));
				}
			}

			var entries = new StreamingAssetEntry[byKey.Count];

			int index = 0;

			foreach (KeyValuePair<string, StreamingAssetEntry> pair in byKey)
				entries[index++] = pair.Value;

			Array.Sort(
				entries,
				(a, b) => string.CompareOrdinal(a.Key, b.Key));

			return entries;
		}
	}
}
