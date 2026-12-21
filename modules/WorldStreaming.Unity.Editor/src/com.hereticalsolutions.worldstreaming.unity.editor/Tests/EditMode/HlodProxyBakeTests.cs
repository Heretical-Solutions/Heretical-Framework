using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.WorldStreaming.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// HLOD proxy bake tests (Stage 9): pyramid build, the proxy refusal
	/// rule (proxy triangles > children × factor → refuse), cost
	/// propagation and hierarchy rewiring around refused nodes.
	/// </summary>
	[TestFixture]
	public class HlodProxyBakeTests
	{
		private static WorldSliceSettings SliceSettings()
		{
			return new WorldSliceSettings { ChunkSize = 10f };
		}

		private static HlodProxyBakeSettings Settings(float factor = 1.0f)
		{
			return new HlodProxyBakeSettings
			{
				MaxProxyToChildTriangleFactor = factor,
			};
		}

		private static WorldSliceCell Cell(
			string key,
			int level,
			int x,
			int y,
			int z)
		{
			WorldSliceSettings settings = SliceSettings();

			return new WorldSliceCell
			{
				Key = key,
				Level = level,
				X = x,
				Y = y,
				Z = z,
				Bounds = WorldSliceCore.GridCellBounds(
					in settings, level, x, y, z),
			};
		}

		/// <summary>Four level-0 cells forming one 2×2 group.</summary>
		private static List<WorldSliceCell> FourCells()
		{
			return new List<WorldSliceCell>
			{
				Cell("cell_L0_0_0_0", 0, 0, 0, 0),
				Cell("cell_L0_1_0_0", 0, 1, 0, 0),
				Cell("cell_L0_0_0_1", 0, 0, 0, 1),
				Cell("cell_L0_1_0_1", 0, 1, 0, 1),
			};
		}

		[Test]
		public void PyramidBuildsParentOverFourCells()
		{
			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			bool hasPyramid = HlodProxyBakeCore.BuildPyramid(
				FourCells(),
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			Assert.IsTrue(hasPyramid);
			Assert.AreEqual(1, nodes.Count);

			HlodProxyNode root = nodes[0];

			Assert.AreEqual("tile_L1_0_0", root.Key);
			Assert.AreEqual(1, root.Level);
			Assert.AreEqual(4, root.ChildKeys.Count);

			Assert.AreEqual("tile_L1_0_0", parentByKey["cell_L0_0_0_0"]);
			Assert.AreEqual("tile_L1_0_0", parentByKey["cell_L0_1_0_1"]);

			// Tile spans 2× the chunk size (minus the 1 mm max-edge inset).
			Assert.AreEqual(19.999f, root.Bounds.Size.X);
			Assert.AreEqual(19.999f, root.Bounds.Size.Z);
		}

		[Test]
		public void LoneChildPromotesWithoutProxy()
		{
			List<WorldSliceCell> cells = FourCells();

			// A fifth cell alone in its own parent group.
			cells.Add(Cell("cell_L0_4_0_4", 0, 4, 0, 4));

			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				cells,
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			// The lone cell never gets a pyramid node or a parent link.
			Assert.AreEqual(1, nodes.Count);
			Assert.IsFalse(parentByKey.ContainsKey("cell_L0_4_0_4"));
		}

		[Test]
		public void RefusalRuleRefusesFatProxy()
		{
			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				FourCells(),
				SliceSettings(),
				Settings(factor: 1.0f),
				nodes,
				parentByKey);

			// Children: 100 tris each (400 total); proxy: 500 → refused.
			HlodProxyReport report = HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (500, 250),
				Settings(factor: 1.0f));

			Assert.AreEqual(1, report.NodesTotal);
			Assert.AreEqual(0, report.NodesAccepted);
			Assert.AreEqual(1, report.NodesRefused);
			Assert.IsFalse(nodes[0].Accepted);

			Assert.AreEqual(400L, nodes[0].ChildTriangles);
			Assert.AreEqual(500, nodes[0].ProxyTriangles);

			StringAssert.StartsWith("REFUSE", report.Lines[0]);
		}

		[Test]
		public void RefusalRuleAcceptsCheapProxy()
		{
			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				FourCells(),
				SliceSettings(),
				Settings(factor: 1.0f),
				nodes,
				parentByKey);

			// Proxy: 300 ≤ 400 → accepted; equality passes too.
			HlodProxyReport report = HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (300, 150),
				Settings(factor: 1.0f));

			Assert.AreEqual(1, report.NodesAccepted);
			Assert.IsTrue(nodes[0].Accepted);

			StringAssert.StartsWith("ACCEPT", report.Lines[0]);
		}

		[Test]
		public void RefusalRuleBoundaryEquality()
		{
			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				FourCells(),
				SliceSettings(),
				Settings(factor: 1.0f),
				nodes,
				parentByKey);

			// Exactly equal (400 == 400 × 1.0) → accepted (exceeds = refuse).
			HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (400, 200),
				Settings(factor: 1.0f));

			Assert.IsTrue(nodes[0].Accepted);
		}

		[Test]
		public void ConfigurableFactorRespected()
		{
			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				FourCells(),
				SliceSettings(),
				Settings(factor: 1.5f),
				nodes,
				parentByKey);

			// 500 > 400 but ≤ 600 (400 × 1.5) → accepted at factor 1.5.
			HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (500, 250),
				Settings(factor: 1.5f));

			Assert.IsTrue(nodes[0].Accepted);
		}

		[Test]
		public void RefusedProxyHandsChildrenCostUpward()
		{
			// 16 cells → 4 level-1 nodes → 1 level-2 node.
			var cells = new List<WorldSliceCell>();

			for (int x = 0; x < 4; x++)
				for (int z = 0; z < 4; z++)
					cells.Add(Cell($"cell_L0_{x}_0_{z}", 0, x, 0, z));

			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				cells,
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			Assert.AreEqual(5, nodes.Count);

			// Level-1 nodes get fat proxies (refused: 500 > 400);
			// the level-2 root gets a cheap one (1000 ≤ 2000 refused-children
			// aggregate → accepted at factor 1.0? 16 × 100 = 1600 full cost
			// carried up from the refused L1 nodes; 1000 ≤ 1600 → accept).
			HlodProxyReport report = HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => node.Level == 1 ? (500, 250) : (1000, 500),
				Settings(factor: 1.0f));

			Assert.AreEqual(5, report.NodesTotal);

			HlodProxyNode root = null;

			foreach (HlodProxyNode node in nodes)
			{
				if (node.Level == 2)
					root = node;
				else
					Assert.IsFalse(node.Accepted, "Level-1 proxies must be refused");
			}

			Assert.IsNotNull(root);

			// The root's children are the refused level-1 nodes: their
			// FULL-DETAIL aggregates (4 × 400 = 1600) carry upward, not
			// their refused proxy costs.
			Assert.AreEqual(1600L, root.ChildTriangles);

			Assert.IsTrue(root.Accepted);
		}

		[Test]
		public void ResolveHierarchyRewiresAroundRefusedNodes()
		{			var cells = new List<WorldSliceCell>();

			for (int x = 0; x < 4; x++)
				for (int z = 0; z < 4; z++)
					cells.Add(Cell($"cell_L0_{x}_0_{z}", 0, x, 0, z));

			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				cells,
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => node.Level == 1 ? (500, 250) : (1000, 500),
				Settings(factor: 1.0f));

			var effectiveParents = new Dictionary<string, string>();

			var emitted = new List<HlodProxyNode>();

			HlodProxyBakeCore.ResolveHierarchy(
				nodes,
				parentByKey,
				effectiveParents,
				emitted);

			// Only the root is emitted.
			Assert.AreEqual(1, emitted.Count);
			Assert.AreEqual("tile_L2_0_0", emitted[0].Key);

			// Every slice cell's effective parent is the accepted root,
			// skipping the refused level-1 nodes.
			foreach (WorldSliceCell cell in cells)
			{
				Assert.IsTrue(effectiveParents.ContainsKey(cell.Key));

				Assert.AreEqual("tile_L2_0_0", effectiveParents[cell.Key]);
			}
		}

		[Test]
		public void DoubleRefusalChainResolvesToNull()
		{
			// Refused L1 AND refused L2: the cells' effective parent must
			// resolve to null (no accepted ancestor exists) — exercising the
			// roots-first resolution order (a refused node's resolution must
			// be ready before its children's).
			var cells = new List<WorldSliceCell>();

			for (int x = 0; x < 4; x++)
				for (int z = 0; z < 4; z++)
					cells.Add(Cell($"cell_L0_{x}_0_{z}", 0, x, 0, z));

			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				cells,
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			// Everything refused.
			HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (9999, 9999),
				Settings(factor: 1.0f));

			var effectiveParents = new Dictionary<string, string>();

			var emitted = new List<HlodProxyNode>();

			HlodProxyBakeCore.ResolveHierarchy(
				nodes,
				parentByKey,
				effectiveParents,
				emitted);

			Assert.AreEqual(0, emitted.Count);

			foreach (WorldSliceCell cell in cells)
			{
				Assert.IsTrue(effectiveParents.ContainsKey(cell.Key));

				Assert.IsNull(effectiveParents[cell.Key]);
			}

			foreach (HlodProxyNode node in nodes)
				Assert.IsNull(node.EffectiveParentKey);
		}

		[Test]
		public void ProxyBakeCellsCarryProxyRole()
		{
			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				FourCells(),
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (300, 150),
				Settings(factor: 1.0f));

			var effectiveParents = new Dictionary<string, string>();

			var emitted = new List<HlodProxyNode>();

			HlodProxyBakeCore.ResolveHierarchy(
				nodes,
				parentByKey,
				effectiveParents,
				emitted);

			List<ManifestBakeCell> proxyCells =
				HlodProxyBakeCore.BuildProxyBakeCells(emitted, Settings());

			Assert.AreEqual(1, proxyCells.Count);

			ManifestBakeCell proxyCell = proxyCells[0];

			Assert.AreEqual("tile_L1_0_0", proxyCell.Key);
			Assert.AreEqual(1, proxyCell.LodLevel);
			Assert.IsNull(proxyCell.ParentKey);
			Assert.AreEqual(1, proxyCell.Assets.Length);
			Assert.AreEqual(StreamingAssetRole.Proxy, proxyCell.Assets[0].Role);
			Assert.AreEqual("proxy", proxyCell.Assets[0].Category);
			Assert.AreEqual(300, proxyCell.Assets[0].TriangleCount);
		}

		[Test]
		public void FullPipelineManifestValidates()
		{
			// End-to-end POCO: slice cells + pyramid → manifest → validator
			// clean — the shape the editor pipeline produces.
			var cells = FourCells();

			var nodes = new List<HlodProxyNode>();

			var parentByKey = new Dictionary<string, string>();

			HlodProxyBakeCore.BuildPyramid(
				cells,
				SliceSettings(),
				Settings(),
				nodes,
				parentByKey);

			HlodProxyBakeCore.Evaluate(
				nodes,
				key => (100L, 50L),
				node => (300, 150),
				Settings(factor: 1.0f));

			var effectiveParents = new Dictionary<string, string>();

			var emitted = new List<HlodProxyNode>();

			HlodProxyBakeCore.ResolveHierarchy(
				nodes,
				parentByKey,
				effectiveParents,
				emitted);

			var bakeCells = new List<ManifestBakeCell>();

			for (int i = 0; i < cells.Count; i++)
			{
				WorldSliceCell cell = cells[i];

				effectiveParents.TryGetValue(cell.Key, out string parent);

				bakeCells.Add(
					new ManifestBakeCell(
						cell.Key,
						parent,
						0,
						in cell.Bounds,
						new[]
						{
							new ManifestBakeAsset(
								$"geom_{i}",
								StreamingAssetRole.Geometry,
								"geometry",
								in cell.Bounds,
								50,
								100),
						},
						StreamingCellFlags.None));
			}

			bakeCells.AddRange(
				HlodProxyBakeCore.BuildProxyBakeCells(emitted, Settings()));

			StreamingManifest manifest = ManifestBakeCore.Bake(
				bakeCells,
				10f,
				2f,
				out ManifestBakeReport report);

			Assert.IsTrue(report.IsValid, $"Pipeline manifest must validate: {report}");

			Assert.AreEqual(5, report.CellCount);

			// Round-trip through the serializer.
			string json = StreamingManifestSerializer.Serialize(manifest);

			StreamingManifest loaded = StreamingManifestSerializer.Deserialize(json);

			ManifestValidationResult validation =
				StreamingManifestValidator.Validate(loaded);

			Assert.IsTrue(validation.IsValid);
		}
	}
}
