using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using HereticalSolutions.WorldStreaming.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Manifest bake tests (Stage 9): bake → serialize → load → validator
	/// clean (round-trip), estimate heuristic, wide-asset hints, validator
	/// wiring.
	/// </summary>
	[TestFixture]
	public class ManifestBakeTests
	{
		private static ManifestBakeAsset Geom(
			string key,
			int vertices,
			int triangles,
			Vector3 min,
			Vector3 max)
		{
			return new ManifestBakeAsset(
				key,
				StreamingAssetRole.Geometry,
				"geometry",
				new AABB3(min, max),
				vertices,
				triangles);
		}

		[Test]
		public void BakeSerializeLoadRoundTripsValidatorClean()
		{
			// Two disjoint level-0 cells with a pyramid parent — the shape
			// the full pipeline produces (grid tiles are inset by 1 mm so
			// face-adjacent siblings don't trip the inclusive overlap test).
			var cells = new List<ManifestBakeCell>
			{
				new ManifestBakeCell(
					"cell_L0_0_0_0",
					"tile_L1_0_0",
					0,
					new AABB3(Vector3.Zero, new Vector3(9.999f)),
					new[]
					{
						Geom("geom_a", 100, 50, new Vector3(1f), new Vector3(5f)),
						Geom("geom_b", 200, 100, new Vector3(2f), new Vector3(8f)),
					},
					StreamingCellFlags.None),

				new ManifestBakeCell(
					"cell_L0_1_0_0",
					"tile_L1_0_0",
					0,
					new AABB3(new Vector3(10f, 0f, 0f), new Vector3(19.999f, 9.999f, 9.999f)),
					new[]
					{
						Geom("geom_c", 300, 150, new Vector3(12f, 1f, 2f), new Vector3(18f, 4f, 6f)),
					},
					StreamingCellFlags.Interior),

				// Pyramid parent tile: one proxy asset.
				new ManifestBakeCell(
					"tile_L1_0_0",
					null,
					1,
					new AABB3(Vector3.Zero, new Vector3(20f, 10f, 10f)),
					new[]
					{
						new ManifestBakeAsset(
							"tile_L1_0_0",
							StreamingAssetRole.Proxy,
							"proxy",
							new AABB3(Vector3.Zero, new Vector3(20f, 10f, 10f)),
							120,
							60),
					},
					StreamingCellFlags.None),
			};

			StreamingManifest manifest = ManifestBakeCore.Bake(
				cells,
				wideAssetTileSize: 10f,
				wideAssetFactor: 2f,
				out ManifestBakeReport report);

			Assert.IsTrue(report.IsValid, $"Bake report must be valid: {report}");
			Assert.AreEqual(3, report.CellCount);
			Assert.AreEqual(4, report.AssetEntryCount);
			Assert.AreEqual(4, report.DistinctAssetCount);
			Assert.Greater(report.TotalEstimatedBytes, 0);

			// Round-trip through the versioned JSON serializer.
			string json = StreamingManifestSerializer.Serialize(manifest);

			StreamingManifest loaded =
				StreamingManifestSerializer.Deserialize(json);

			Assert.AreEqual(manifest.CellCount, loaded.CellCount);

			ManifestValidationResult validation =
				StreamingManifestValidator.Validate(loaded);

			Assert.IsTrue(
				validation.IsValid,
				$"Loaded manifest must validate clean: {string.Join("; ", System.Linq.Enumerable.Select(validation.Issues, i => i.ToString()))}");

			// Parent links survive the round-trip.
			Assert.IsTrue(
				loaded.TryGet(new StreamingCellId(0, "cell_L0_0_0_0"), out StreamingCellDescriptor loadedCell)
				|| TryGetByName(loaded, "cell_L0_0_0_0", out loadedCell));

			Assert.AreEqual("tile_L1_0_0", loadedCell.ParentId.Name);
		}

		[Test]
		public void BakeReportFlagsWideAssets()
		{
			var cells = new List<ManifestBakeCell>
			{
				new ManifestBakeCell(
					"cell_L0_0_0_0",
					null,
					0,
					new AABB3(Vector3.Zero, new Vector3(10f)),
					new[]
					{
						// 30 m horizontal span > 2× the 10 m tile.
						Geom("monorail_wide", 1000, 500, new Vector3(-5f, 0f, -5f), new Vector3(25f, 4f, 5f)),
					},
					StreamingCellFlags.None),
			};

			ManifestBakeCore.Bake(
				cells,
				wideAssetTileSize: 10f,
				wideAssetFactor: 2f,
				out ManifestBakeReport report);

			Assert.AreEqual(1, report.WideAssetHints.Count);
			StringAssert.Contains("monorail_wide", report.WideAssetHints[0]);
		}

		[Test]
		public void BakeReportSurfacesValidatorIssues()
		{
			// An orphan parent link must show up as an error.
			var cells = new List<ManifestBakeCell>
			{
				new ManifestBakeCell(
					"cell_orphan",
					"missing_parent",
					0,
					new AABB3(Vector3.Zero, new Vector3(10f)),
					new[]
					{
						Geom("geom_a", 100, 50, new Vector3(1f), new Vector3(5f)),
					},
					StreamingCellFlags.None),
			};

			ManifestBakeCore.Bake(
				cells,
				0f,
				0f,
				out ManifestBakeReport report);

			Assert.IsFalse(report.IsValid);
			Assert.AreEqual(1, report.ErrorCount);

			bool sawOrphan = false;

			for (int i = 0; i < report.Issues.Count; i++)
				if (report.Issues[i].Code == ManifestIssueCode.OrphanCell)
					sawOrphan = true;

			Assert.IsTrue(sawOrphan, "Orphan cell must be reported");
		}

		[Test]
		public void EstimateSanityRounding()
		{
			// Vertices × 56 + indices × 4, rounded up to whole KB.
			long bytes = ManifestBakeCore.EstimateAssetBytes(
				new ManifestBakeAsset(
					"k",
					StreamingAssetRole.Geometry,
					"geometry",
					AABB3.FromCenterRadius(Vector3.Zero, 1f),
					24,
					12));

			long expectedRaw = 24L * 56L + 12L * 3L * 4L; // 1344 + 144 = 1488

			long expected = (expectedRaw + 1023L) / 1024L * 1024L; // 2048

			Assert.AreEqual(expected, bytes);

			// Negative/degenerate input never produces a negative estimate.
			long degenerate = ManifestBakeCore.EstimateAssetBytes(
				new ManifestBakeAsset(
					"k",
					StreamingAssetRole.Geometry,
					"geometry",
					AABB3.FromCenterRadius(Vector3.Zero, 1f),
					0,
					0));

			Assert.GreaterOrEqual(degenerate, 0);
		}

		[Test]
		public void DuplicateAssetsWithinCellAreDeduplicated()
		{
			var cells = new List<ManifestBakeCell>
			{
				new ManifestBakeCell(
					"cell_L0_0_0_0",
					null,
					0,
					new AABB3(Vector3.Zero, new Vector3(10f)),
					new[]
					{
						Geom("dup", 100, 50, new Vector3(1f), new Vector3(5f)),
						Geom("dup", 100, 50, new Vector3(2f), new Vector3(6f)),
					},
					StreamingCellFlags.None),
			};

			StreamingManifest manifest = ManifestBakeCore.BuildManifest(cells);

			Assert.IsTrue(
				manifest.TryGet(new StreamingCellId(1, "cell_L0_0_0_0"), out StreamingCellDescriptor cell)
				|| TryGetByName(manifest, "cell_L0_0_0_0", out cell));

			Assert.AreEqual(1, cell.Assets.Length);
		}

		private static bool TryGetByName(
			StreamingManifest manifest,
			string name,
			out StreamingCellDescriptor descriptor)
		{
			foreach (StreamingCellDescriptor cell in manifest.All)
				if (cell.Id.Name == name)
				{
					descriptor = cell;
					return true;
				}

			descriptor = default;
			return false;
		}
	}
}
