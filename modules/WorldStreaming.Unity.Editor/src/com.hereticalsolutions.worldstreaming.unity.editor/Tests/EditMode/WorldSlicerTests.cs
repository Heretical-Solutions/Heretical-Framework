using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using HereticalSolutions.WorldStreaming.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Slicer logic tests (Stage 9): multi-cell membership from world AABBs
	/// (spec §2.1 — rotated/wide assets), boundary semantics, quadtree
	/// subdivision and manual authoring overrides.
	/// </summary>
	[TestFixture]
	public class WorldSlicerTests
	{
		private static WorldSliceSettings Settings(float chunkSize = 10f)
		{
			return new WorldSliceSettings { ChunkSize = chunkSize };
		}

		private static WorldSliceItem Item(
			string key,
			Vector3 min,
			Vector3 max,
			string[] overrideKeys = null,
			StreamingCellFlags flags = StreamingCellFlags.None)
		{
			return new WorldSliceItem(
				key,
				new AABB3(min, max),
				overrideKeys != null && overrideKeys.Length > 0,
				overrideKeys,
				flags);
		}

		private static List<string> Membership(
			in WorldSliceSettings settings,
			in AABB3 bounds)
		{
			var result = new List<string>();

			WorldSliceCore.MembershipForBounds(in settings, in bounds, result);

			return result;
		}

		[Test]
		public void SmallObjectLandsInOneCell()
		{
			WorldSliceSettings settings = Settings();

			var bounds = new AABB3(new Vector3(3f, 1f, 3f), new Vector3(5f, 2f, 5f));

			List<string> keys = Membership(in settings, in bounds);

			Assert.AreEqual(1, keys.Count);
			Assert.AreEqual("cell_L0_0_0_0", keys[0]);
		}

		[Test]
		public void ObjectSpanningBoundaryLandsInTwoCells()
		{
			WorldSliceSettings settings = Settings();

			// Crosses the x=10 cell edge.
			var bounds = new AABB3(new Vector3(9f, 1f, 3f), new Vector3(11f, 2f, 5f));

			List<string> keys = Membership(in settings, in bounds);

			Assert.AreEqual(2, keys.Count);
			Assert.Contains("cell_L0_0_0_0", keys);
			Assert.Contains("cell_L0_1_0_0", keys);
		}

		[Test]
		public void RotatedWideAssetMembership()
		{
			WorldSliceSettings settings = Settings();

			// The world AABB of a long beam rotated 45°: the original local
			// OBB is 50 × 2 × 2; rotated in the XZ plane its world AABB is
			// ≈ 36.77 × 36.77 in the horizontal plane — spanning 4×4 cells
			// (the §2.1 "fat-AABB" case).
			float diagonal = 0.5f * (50f * System.MathF.Cos(System.MathF.PI / 4f) + 2f * System.MathF.Sin(System.MathF.PI / 4f));

			var bounds = new AABB3(
				new Vector3(-diagonal, -1f, -diagonal),
				new Vector3(diagonal, 1f, diagonal));

			List<string> keys = Membership(in settings, in bounds);

			// 4 × 4 XZ cells × 2 Y cells (the 2 m tall beam crosses y=0).
			Assert.AreEqual(32, keys.Count);

			Assert.Contains("cell_L0_-2_-1_-2", keys);
			Assert.Contains("cell_L0_-2_0_-2", keys);
			Assert.Contains("cell_L0_1_0_1", keys);
			Assert.Contains("cell_L0_0_0_0", keys);
		}

		[Test]
		public void RotatedAssetRoundTripThroughRotationMatrix()
		{
			WorldSliceSettings settings = Settings();

			// Build the TRUE world AABB of a rotated box by rotating its
			// corners with a Y-rotation matrix (the producer-side math —
			// renderer.bounds does exactly this on the Unity side).
			var localHalf = new Vector3(25f, 1f, 1f);

			Matrix4x4 rotation = Matrix4x4.CreateRotationY(System.MathF.PI / 4f);

			var center = new Vector3(50f, 0f, 50f);

			Vector3 min = new Vector3(float.MaxValue);
			Vector3 max = new Vector3(float.MinValue);

			for (int cx = 0; cx < 2; cx++)
				for (int cy = 0; cy < 2; cy++)
					for (int cz = 0; cz < 2; cz++)
					{
						var corner = new Vector3(
							cx == 0 ? -localHalf.X : localHalf.X,
							cy == 0 ? -localHalf.Y : localHalf.Y,
							cz == 0 ? -localHalf.Z : localHalf.Z);

						Vector3 rotated = Vector3.Transform(corner, rotation) + center;

						min = Vector3.Min(min, rotated);

						max = Vector3.Max(max, rotated);
					}

			var bounds = new AABB3(min, max);

			List<string> keys = Membership(in settings, in bounds);

			// Rotated 45°, the 50 m beam spans ≈ 18.4 m on X and Z around
			// its (50, 50) center: cells 3..6 × 3..6 on X/Z, and 2 Y cells
			// (the 2 m tall beam crosses y=0) = 32 cells.
			Assert.AreEqual(32, keys.Count);

			Assert.Contains("cell_L0_3_-1_3", keys);
			Assert.Contains("cell_L0_3_0_3", keys);
			Assert.Contains("cell_L0_6_0_6", keys);
		}

		[Test]
		public void FaceTouchCountsAsMembershipWithZeroTolerance()
		{
			WorldSliceSettings settings = Settings();

			settings.BoundaryTolerance = 0f;

			// The bounds END exactly on the x=10 cell face.
			var bounds = new AABB3(new Vector3(5f, 1f, 3f), new Vector3(10f, 2f, 5f));

			List<string> keys = Membership(in settings, in bounds);

			Assert.AreEqual(2, keys.Count);
			Assert.Contains("cell_L0_0_0_0", keys);
			Assert.Contains("cell_L0_1_0_0", keys);
		}

		[Test]
		public void FaceTouchExcludedWithPositiveTolerance()
		{
			WorldSliceSettings settings = Settings();

			settings.BoundaryTolerance = 0.001f;

			var bounds = new AABB3(new Vector3(5f, 1f, 3f), new Vector3(10f, 2f, 5f));

			List<string> keys = Membership(in settings, in bounds);

			Assert.AreEqual(1, keys.Count);
			Assert.AreEqual("cell_L0_0_0_0", keys[0]);
		}

		[Test]
		public void NegativeCoordinatesFloorCorrectly()
		{
			WorldSliceSettings settings = Settings();

			// A point just below 0 belongs to tile -1 (floor, not truncate).
			var bounds = new AABB3(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.1f, -0.1f, -0.1f));

			List<string> keys = Membership(in settings, in bounds);

			Assert.AreEqual(1, keys.Count);
			Assert.AreEqual("cell_L0_-1_-1_-1", keys[0]);
		}

		[Test]
		public void OriginShiftsMembership()
		{
			WorldSliceSettings settings = Settings();

			settings.Origin = new Vector3(10f, 0f, 10f);

			// In world space this box sits at x∈[10,12] — with the origin
			// at (10, 10) that is tile (0, 0), not (1, 1).
			var bounds = new AABB3(new Vector3(10.5f, 1f, 10.5f), new Vector3(12f, 2f, 12f));

			List<string> keys = Membership(in settings, in bounds);

			Assert.AreEqual(1, keys.Count);
			Assert.AreEqual("cell_L0_0_0_0", keys[0]);
		}

		[Test]
		public void OverrideReplacesBoundsMembership()
		{
			WorldSliceSettings settings = Settings();

			var item = Item(
				"pinned_prop",
				new Vector3(3f, 1f, 3f),
				new Vector3(5f, 2f, 5f),
				overrideKeys: new[] { "cell_L0_9_0_9", "cell_L0_9_0_8" });

			var result = WorldSliceCore.Slice(in settings, new[] { item });

			Assert.AreEqual(2, result.Cells.Count);
			Assert.AreEqual(1, result.OverriddenItemCount);

			foreach (WorldSliceCell cell in result.Cells)
				Assert.IsTrue(cell.Key.StartsWith("cell_L0_9_"));
		}

		[Test]
		public void SliceAggregatesFlagsAndSortsCells()
		{
			WorldSliceSettings settings = Settings();

			var a = Item(
				"a",
				new Vector3(3f, 1f, 3f),
				new Vector3(5f, 2f, 5f),
				flags: StreamingCellFlags.Interior);

			var b = Item(
				"b",
				new Vector3(4f, 1f, 4f),
				new Vector3(6f, 2f, 6f),
				flags: StreamingCellFlags.Pinned);

			WorldSliceResult result = WorldSliceCore.Slice(in settings, new[] { a, b });

			Assert.AreEqual(1, result.Cells.Count);

			WorldSliceCell cell = result.Cells[0];

			Assert.AreEqual(2, cell.ItemIndices.Count);

			Assert.AreEqual(
				StreamingCellFlags.Interior | StreamingCellFlags.Pinned,
				cell.Flags);

			Assert.AreEqual(2, result.AssignmentCount);
		}

		[Test]
		public void QuadtreeSubdividesDenseTiles()
		{
			WorldSliceSettings settings = Settings();

			settings.UseQuadtree = true;
			settings.MaxAssignmentsPerCell = 2;
			settings.MaxQuadtreeDepth = 2;

			// Three NON-OVERLAPPING items inside one level-0 tile (each
			// lands in exactly one level-0 cell: 3 assignments > cap 2).
			var items = new List<WorldSliceItem>();

			for (int i = 0; i < 3; i++)
			{
				items.Add(
					Item(
						$"dense_{i}",
						new Vector3(1f + i * 2f, 1f, 1f),
						new Vector3(1.5f + i * 2f, 1.5f, 1.5f)));
			}

			// One far item keeps another level-0 tile occupied.
			items.Add(
				Item(
					"far",
					new Vector3(50f, 1f, 50f),
					new Vector3(51f, 1.5f, 51f)));

			WorldSliceResult result = WorldSliceCore.Slice(in settings, items);

			// The dense tile (3 items > cap 2) subdivides into level-1
			// tiles; the sparse tile stays level 0.
			bool sawLevel1 = false;
			bool sawLevel0Far = false;

			foreach (WorldSliceCell cell in result.Cells)
			{
				if (cell.Level == 1)
					sawLevel1 = true;

				if (cell.Key == "cell_L0_5_0_5")
					sawLevel0Far = true;
			}

			Assert.IsTrue(sawLevel1, "Dense tile should subdivide");
			Assert.IsTrue(sawLevel0Far, "Sparse tile should stay level 0");

			// The dense tile's level-0 key is REPLACED by its children.
			foreach (WorldSliceCell cell in result.Cells)
				Assert.AreNotEqual("cell_L0_0_0_0", cell.Key);
		}

		[Test]
		public void QuadtreeRespectsDepthCap()
		{
			WorldSliceSettings settings = Settings();

			settings.UseQuadtree = true;
			settings.MaxAssignmentsPerCell = 1;
			settings.MaxQuadtreeDepth = 1;

			// Four coincident items: cannot separate below cap at depth 1.
			var items = new List<WorldSliceItem>();

			for (int i = 0; i < 4; i++)
			{
				items.Add(
					Item(
						$"coincident_{i}",
						new Vector3(2f, 1f, 2f),
						new Vector3(3f, 2f, 3f)));
			}

			WorldSliceResult result = WorldSliceCore.Slice(in settings, items);

			foreach (WorldSliceCell cell in result.Cells)
				Assert.LessOrEqual(cell.Level, 1, "Depth cap must hold");

			// Every item is still covered.
			int covered = 0;

			foreach (WorldSliceCell cell in result.Cells)
				covered += cell.ItemIndices.Count;

			Assert.AreEqual(4, covered);
		}

		[Test]
		public void GridKeyRoundTrips()
		{
			string key = WorldSliceCore.FormatGridCellKey("cell", 2, -3, 4, -5);

			Assert.AreEqual("cell_L2_-3_4_-5", key);

			Assert.IsTrue(
				WorldSliceCore.TryParseGridCellKey(key, out int level, out int x, out int y, out int z));

			Assert.AreEqual(2, level);
			Assert.AreEqual(-3, x);
			Assert.AreEqual(4, y);
			Assert.AreEqual(-5, z);

			Assert.IsFalse(
				WorldSliceCore.TryParseGridCellKey("not_a_grid_key", out _, out _, out _, out _));

			Assert.IsFalse(
				WorldSliceCore.TryParseGridCellKey(null, out _, out _, out _, out _));
		}

		[Test]
		public void GridCellBoundsAlignToOrigin()
		{
			WorldSliceSettings settings = Settings();

			AABB3 bounds = WorldSliceCore.GridCellBounds(in settings, 0, 1, 0, -2);

			Assert.AreEqual(new Vector3(10f, 0f, -20f), bounds.Min);

			// The max edge is inset by BoundsInset (1 mm) so face-adjacent
			// siblings never intersect under the inclusive overlap test.
			Assert.AreEqual(
				new Vector3(19.999f, 9.999f, -10.001f),
				bounds.Max);

			// Level 1 halves the tile (1 mm inset on the max edge).
			AABB3 half = WorldSliceCore.GridCellBounds(in settings, 1, 2, 0, -4);

			Assert.AreEqual(new Vector3(10f, 0f, -20f), half.Min);

			Assert.AreEqual(15f, half.Max.X, 0.002f);
			Assert.AreEqual(5f, half.Max.Y, 0.002f);
			Assert.AreEqual(-15f, half.Max.Z, 0.002f);
		}
	}
}
