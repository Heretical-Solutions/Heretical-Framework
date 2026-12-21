using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// HLOD pyramid structure and LOD metric tests (Stage 5): hierarchy
	/// coverage, validation errors, distance-band and screen-error metrics,
	/// selection (resolved-parent suppression), controller-level hysteresis.
	/// </summary>
	[TestFixture]
	public class HlodPyramidAndMetricsTests
	{
		// ---- Fixture builders -------------------------------------------

		/// <summary>
		/// 2×2 leaves at level 0 — c1(-5,-5) + c2(5,-5) under pA(0,-5),
		/// c3(-5,5) + c4(5,5) under pB(0,5) — both parents at level 1,
		/// root r at level 2. All half-extents 5 (parents 10).
		/// </summary>
		private static StreamingManifest QuadChain()
		{
			var builder = new StreamingManifestBuilder();

			void AddCell(string name, string parent, int lod, float cx, float cz, float half)
			{
				builder.Add(
					name,
					parent,
					lod,
					AABB3.FromCenterRadius(new Vector3(cx, 0f, cz), half),
					1f,
					1024,
					null,
					StreamingCellFlags.None);
			}

			AddCell("c1", "pA", 0, -5f, -5f, 5f);
			AddCell("c2", "pA", 0, 5f, -5f, 5f);
			AddCell("c3", "pB", 0, -5f, 5f, 5f);
			AddCell("c4", "pB", 0, 5f, 5f, 5f);
			AddCell("pA", "r", 1, 0f, -5f, 10f);
			AddCell("pB", "r", 1, 0f, 5f, 10f);
			AddCell("r", null, 2, 0f, 0f, 15f);

			return builder.Build();
		}

		private static StreamingCellId Id(StreamingManifest manifest, int ordinal)
		{
			foreach (StreamingCellDescriptor descriptor in manifest.All)
				if (descriptor.Id.Ordinal == ordinal)
					return descriptor.Id;

			throw new InvalidOperationException($"No cell with ordinal {ordinal}");
		}

		private static int Ordinal(StreamingManifest manifest, string name)
		{
			foreach (StreamingCellDescriptor descriptor in manifest.All)
				if (descriptor.Id.Name == name)
					return descriptor.Id.Ordinal;

			throw new InvalidOperationException($"No cell named {name}");
		}

		private static StreamingCellDescriptor Descriptor(
			int ordinal,
			Vector3 center,
			float halfExtent,
			float screenErrorMetric)
		{
			StreamingCellDescriptor descriptor = StreamingTestHelpers.Cell(
				ordinal,
				center,
				halfExtent);

			descriptor.ScreenErrorMetric = screenErrorMetric;

			return descriptor;
		}

		// ---- Pyramid structure ------------------------------------------

		[Test]
		public void Pyramid_EveryLevel0Cell_HasFullAncestorChain()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			string[] leaves = { "c1", "c2", "c3", "c4" };

			for (int i = 0; i < leaves.Length; i++)
			{
				StreamingCellId leaf = Id(manifest, Ordinal(manifest, leaves[i]));

				Assert.AreEqual(0, pyramid.GetLevel(leaf));

				StreamingCellId parent = pyramid.GetParent(leaf);

				Assert.IsFalse(parent.IsNull);
				Assert.AreEqual(1, pyramid.GetLevel(parent));

				StreamingCellId grand = pyramid.GetParent(parent);

				Assert.IsFalse(grand.IsNull);
				Assert.AreEqual(2, pyramid.GetLevel(grand));

				Assert.IsTrue(pyramid.GetParent(grand).IsNull);
			}
		}

		[Test]
		public void Pyramid_ChildrenMatchManifestParentLinks()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			var children = new List<StreamingCellId>();

			StreamingCellId pA = Id(manifest, Ordinal(manifest, "pA"));

			pyramid.GetChildren(pA, children);

			Assert.AreEqual(2, children.Count);

			for (int i = 0; i < children.Count; i++)
				Assert.AreEqual(pA, pyramid.GetParent(children[i]));

			StreamingCellId root = Id(manifest, Ordinal(manifest, "r"));

			pyramid.GetChildren(root, children);

			Assert.AreEqual(4, children.Count);

			var descendants = new List<StreamingCellId>();

			pyramid.GetDescendants(root, descendants);

			Assert.AreEqual(6, descendants.Count);
		}

		[Test]
		public void Pyramid_RootsAndDepth()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			Assert.AreEqual(3, pyramid.Depth);

			Assert.AreEqual(1, pyramid.Roots.Count);

			Assert.AreEqual(Ordinal(manifest, "r"), pyramid.Roots[0].Ordinal);

			Assert.IsTrue(pyramid.IsLeaf(Id(manifest, Ordinal(manifest, "c1"))));

			Assert.IsFalse(pyramid.IsLeaf(Id(manifest, Ordinal(manifest, "pA"))));
		}

		[Test]
		public void Pyramid_UnknownParent_Throws()
		{
			var builder = new StreamingManifestBuilder();

			builder.Add(
				"orphan",
				"missing",
				0,
				AABB3.FromCenterRadius(Vector3.Zero, 5f),
				1f,
				1024,
				null,
				StreamingCellFlags.None);

			Assert.Throws<ArgumentException>(() => new HlodPyramid(builder.Build()));
		}

		[Test]
		public void Pyramid_ParentLevelNotGreater_Throws()
		{
			// Builder order matters: the parent is interned before the child
			// so the parent-id lookup resolves.
			var builder = new StreamingManifestBuilder();

			builder.Add(
				"flat_parent",
				null,
				0,
				AABB3.FromCenterRadius(Vector3.Zero, 10f),
				1f,
				1024,
				null,
				StreamingCellFlags.None);

			builder.Add(
				"flat_child",
				"flat_parent",
				0,
				AABB3.FromCenterRadius(Vector3.Zero, 5f),
				1f,
				1024,
				null,
				StreamingCellFlags.None);

			Assert.Throws<ArgumentException>(() => new HlodPyramid(builder.Build()));
		}

		[Test]
		public void Pyramid_FlatManifest_TreatedAsRoots()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(20f, 0f, 0f), 5f));

			var pyramid = new HlodPyramid(manifest);

			Assert.AreEqual(1, pyramid.Depth);

			Assert.AreEqual(2, pyramid.Roots.Count);

			Assert.IsTrue(pyramid.IsLeaf(Id(manifest, 1)));

			var descendants = new List<StreamingCellId>();

			pyramid.GetDescendants(Id(manifest, 1), descendants);

			Assert.AreEqual(0, descendants.Count);
		}

		// ---- Distance-band metric ----------------------------------------

		[Test]
		public void DistanceBands_Oracle_BelowBetweenBeyond()
		{
			var metric = new DistanceBandsLodMetric(new[] { 50f, 150f });

			StreamingCellDescriptor cell = Descriptor(1, Vector3.Zero, 5f, 1f);

			Assert.AreEqual(
				0,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 25f, 1080f, 0.5f));

			// Band boundary resolves at the finer level (strictly-greater).
			Assert.AreEqual(
				0,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 50f, 1080f, 0.5f));

			Assert.AreEqual(
				1,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 100f, 1080f, 0.5f));

			Assert.AreEqual(
				1,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 150f, 1080f, 0.5f));

			Assert.AreEqual(
				2,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 300f, 1080f, 0.5f));
		}

		[Test]
		public void DistanceBands_MonotoneNonDecreasing_InDistance()
		{
			var metric = new DistanceBandsLodMetric(new[] { 50f, 150f });

			StreamingCellDescriptor cell = Descriptor(1, Vector3.Zero, 5f, 1f);

			int previous = -1;

			for (float distance = 0f; distance <= 400f; distance += 7.5f)
			{
				int level = metric.ComputeTargetLevel(
					in cell,
					Vector3.Zero,
					distance,
					1080f,
					0.5f);

				Assert.GreaterOrEqual(level, previous);

				previous = level;
			}
		}

		[Test]
		public void DistanceBands_InvalidThresholds_Throw()
		{
			Assert.Throws<ArgumentException>(
				() => new DistanceBandsLodMetric(new[] { 150f, 50f }));

			Assert.Throws<ArgumentNullException>(
				() => new DistanceBandsLodMetric(null));
		}

		// ---- Screen-space-error metric -----------------------------------

		[Test]
		public void ScreenError_PromoteBelowTau_DemoteAboveTauTimesHysteresis()
		{
			// error_px = (SEM/d)·(1080/(2·tan30°)) = (SEM/d)·935.3.
			// τ = 1, h = 0.2 → demote limit = 1.2 px.
			// SEM = 10: d=8000 → error 1.17 px (below limit: level rises)
			//           d=5    → error 1871 px (way above: full detail)
			var metric = new ScreenSpaceErrorLodMetric(1f, 0.2f);

			StreamingCellDescriptor cell = Descriptor(1, Vector3.Zero, 5f, 10f);

			Assert.Greater(
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 8000f, 1080f, 0.57735026f),
				0);

			Assert.AreEqual(
				0,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 5f, 1080f, 0.57735026f));
		}

		[Test]
		public void ScreenError_LevelCount_ProportionalToUndershoot()
		{
			var metric = new ScreenSpaceErrorLodMetric(1f, 0.2f);

			StreamingCellDescriptor cell = Descriptor(1, Vector3.Zero, 5f, 10f);

			int near = metric.ComputeTargetLevel(in cell, Vector3.Zero, 7f, 1080f, 0.57735026f);

			// d=30000: error 0.31 px → two doublings before the limit.
			int far = metric.ComputeTargetLevel(in cell, Vector3.Zero, 30000f, 1080f, 0.57735026f);

			Assert.AreEqual(0, near);

			Assert.GreaterOrEqual(far, 2);
		}

		[Test]
		public void ScreenError_DegenerateInputs_ResolveFullDetail()
		{
			var metric = new ScreenSpaceErrorLodMetric(1f, 0.2f);

			StreamingCellDescriptor cell = Descriptor(1, Vector3.Zero, 5f, 10f);

			// Inside the bounds.
			Assert.AreEqual(
				0,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 0f, 1080f, 0.57735026f));

			// Broken viewport.
			Assert.AreEqual(
				0,
				metric.ComputeTargetLevel(in cell, Vector3.Zero, 50f, 0f, 0.57735026f));

			// No baked metric.
			StreamingCellDescriptor noMetric = Descriptor(2, Vector3.Zero, 5f, 0f);

			Assert.AreEqual(
				0,
				metric.ComputeTargetLevel(in noMetric, Vector3.Zero, 50f, 1080f, 0.57735026f));

			Assert.Throws<ArgumentOutOfRangeException>(
				() => new ScreenSpaceErrorLodMetric(0f));
		}

		// ---- Selection rule ----------------------------------------------

		[Test]
		public void Selection_AllFar_ResolvesToRoot()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			var controller = new HlodController(
				pyramid,
				new DistanceBandsLodMetric(new[] { 50f, 150f, 500f }));

			var candidates = new List<StreamingCellId>
			{
				Id(manifest, Ordinal(manifest, "c1")),
				Id(manifest, Ordinal(manifest, "c2")),
				Id(manifest, Ordinal(manifest, "c3")),
				Id(manifest, Ordinal(manifest, "c4")),
			};

			var targets = new List<KeyValuePair<StreamingCellId, int>>();

			controller.ComputeTargetLevels(
				candidates,
				new Vector3(0f, 0f, 800f),
				targets);

			// Every leaf resolves to the root: one pair, the root id.
			Assert.AreEqual(1, targets.Count);

			Assert.AreEqual(Ordinal(manifest, "r"), targets[0].Key.Ordinal);

			Assert.AreEqual(2, targets[0].Value);
		}

		[Test]
		public void Selection_AllNear_ResolvesToLeaves()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			var controller = new HlodController(
				pyramid,
				new DistanceBandsLodMetric(new[] { 50f, 150f, 500f }));

			var candidates = new List<StreamingCellId>
			{
				Id(manifest, Ordinal(manifest, "c1")),
				Id(manifest, Ordinal(manifest, "c2")),
				Id(manifest, Ordinal(manifest, "c3")),
				Id(manifest, Ordinal(manifest, "c4")),
			};

			var targets = new List<KeyValuePair<StreamingCellId, int>>();

			controller.ComputeTargetLevels(candidates, Vector3.Zero, targets);

			Assert.AreEqual(4, targets.Count);

			for (int i = 0; i < targets.Count; i++)
				Assert.AreEqual(0, targets[i].Value);
		}

		[Test]
		public void Selection_Mixed_NearSubtreeFine_FarSubtreeCoarse()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			// Bands {3, 150, 500}; view at c1's centre: c1 at distance 0
			// (level 0), its sibling c2 at 5 (level 1 → pA), pB's leaves at
			// 5+ (level 1 → pB). pA's subtree is demoted by the finer
			// requirement of c1 (finest-first conflict resolution); pB's
			// subtree stays coarse.
			var controller = new HlodController(
				pyramid,
				new DistanceBandsLodMetric(new[] { 3f, 150f, 500f }));

			var candidates = new List<StreamingCellId>
			{
				Id(manifest, Ordinal(manifest, "c1")),
				Id(manifest, Ordinal(manifest, "c2")),
				Id(manifest, Ordinal(manifest, "c3")),
				Id(manifest, Ordinal(manifest, "c4")),
			};

			var targets = new List<KeyValuePair<StreamingCellId, int>>();

			controller.ComputeTargetLevels(
				candidates,
				new Vector3(-5f, 0f, -5f),
				targets);

			var ordinals = new HashSet<int>();

			for (int i = 0; i < targets.Count; i++)
				ordinals.Add(targets[i].Key.Ordinal);

			Assert.IsTrue(ordinals.Contains(Ordinal(manifest, "c1")), "c1 fine");
			Assert.IsTrue(ordinals.Contains(Ordinal(manifest, "c2")), "c2 fine (pA demoted by c1)");
			Assert.IsTrue(ordinals.Contains(Ordinal(manifest, "pB")), "pB coarse");
			Assert.IsFalse(ordinals.Contains(Ordinal(manifest, "pA")));
			Assert.IsFalse(ordinals.Contains(Ordinal(manifest, "r")));
			Assert.IsFalse(ordinals.Contains(Ordinal(manifest, "c3")));
			Assert.IsFalse(ordinals.Contains(Ordinal(manifest, "c4")));
		}

		[Test]
		public void Selection_FlatCells_PassThrough()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f),
				StreamingTestHelpers.Cell(2, new Vector3(500f, 0f, 0f), 5f));

			var pyramid = new HlodPyramid(manifest);

			var controller = new HlodController(
				pyramid,
				new DistanceBandsLodMetric(new[] { 10f }));

			var targets = new List<KeyValuePair<StreamingCellId, int>>();

			controller.ComputeTargetLevels(
				new List<StreamingCellId> { Id(manifest, 1), Id(manifest, 2) },
				Vector3.Zero,
				targets);

			Assert.AreEqual(2, targets.Count);

			for (int i = 0; i < targets.Count; i++)
				Assert.AreEqual(0, targets[i].Value);
		}

		// ---- Controller-level hysteresis ---------------------------------

		[Test]
		public void Hysteresis_Controller_SticksAtBandBoundary()
		{
			StreamingManifest manifest = QuadChain();

			var pyramid = new HlodPyramid(manifest);

			var metric = new DistanceBandsLodMetric(new[] { 50f, 150f, 500f });

			StreamingCellId c2 = Id(manifest, Ordinal(manifest, "c2")); // center (5,0,-5), half 5

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out _,
				metric,
				HlodTransitionMode.ChildrenFirst,
				0.1f);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			// Anchor at origin: c2 at distance 0 → level 0 committed.
			var anchor = StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 1000f, 1200f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(c2));

			// Retreat to distance 54 from c2's bounds: raw level 1 (above
			// the 50 band) but within the 50·(1+0.1)=55 hysteresis margin →
			// must stick at full detail, no promotion.
			var anchor2 = StreamingTestHelpers.BareAnchor(
				1,
				new Vector3(5f, 0f, -54f),
				1000f,
				1200f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor2);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(c2));

			Assert.AreNotEqual(
				CellState.Resident,
				scheduler.GetState(Id(manifest, Ordinal(manifest, "pA"))));
		}
	}
}
