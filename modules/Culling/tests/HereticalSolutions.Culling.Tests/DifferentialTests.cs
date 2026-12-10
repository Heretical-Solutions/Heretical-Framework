using System;
using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

using static HereticalSolutions.Culling.Tests.CullingTestHelpers;

namespace HereticalSolutions.Culling.Tests
{
	/// <summary>
	/// Differential tests: the culler backends (linear, LooseOctree3D,
	/// StaticBVH) must agree with the brute-force linear reference on
	/// seeded random worlds and views.
	/// </summary>
	[TestFixture]
	public class DifferentialTests
	{
		private struct TypedCountingVisitor : ICullVisitor<TestCullable>
		{
			public int Total;
			public int Visible;

			public bool Visit(TestCullable item, ECullClassification classification)
			{
				Total++;

				if (classification != ECullClassification.Culled)
				{
					Visible++;
				}

				return true;
			}
		}

		private static readonly ulong[] MASK_PALETTE =
		{
			1UL << 0,
			1UL << 1,
			1UL << 5,
			(1UL << 0) | (1UL << 3),
			ulong.MaxValue,
		};

		private static readonly float[] DISTANCE_PALETTE =
		{
			float.PositiveInfinity,
			float.PositiveInfinity,
			25f,
			60f,
		};

		[Test]
		public void Cull_Vs_BruteForce_Linear_Seeded()
		{
			for (int seed = 1; seed <= 3; seed++)
			{
				var rng = new Random(seed);

				List<TestCullable> items = RandomItems(
					rng, 300, 60f, MASK_PALETTE, DISTANCE_PALETTE);

				CullingView view = PerspectiveView(
					new Vector3(NextRange(rng, -20f, 20f), NextRange(rng, -20f, 20f), NextRange(rng, -20f, 20f)),
					yawDegrees: NextRange(rng, -180f, 180f),
					pitchDegrees: NextRange(rng, -60f, 60f),
					far: NextRange(rng, 40f, 120f),
					mask: MASK_PALETTE[rng.Next(MASK_PALETTE.Length)],
					maxDistance: rng.Next(2) == 0 ? float.PositiveInfinity : 50f);

				AssertMatchesBruteForce(view, items, FrustumCuller.Instance);
			}
		}

		[Test]
		public void Cull_Vs_BruteForce_Octree_Seeded()
		{
			for (int seed = 11; seed <= 13; seed++)
			{
				var rng = new Random(seed);

				List<TestCullable> items = RandomItems(
					rng, 300, 60f, MASK_PALETTE, DISTANCE_PALETTE);

				var octree = BuildOctree(items);

				CullingView view = PerspectiveView(
					new Vector3(NextRange(rng, -20f, 20f), NextRange(rng, -20f, 20f), NextRange(rng, -20f, 20f)),
					yawDegrees: NextRange(rng, -180f, 180f),
					pitchDegrees: NextRange(rng, -60f, 60f),
					far: NextRange(rng, 40f, 120f),
					mask: MASK_PALETTE[rng.Next(MASK_PALETTE.Length)],
					maxDistance: rng.Next(2) == 0 ? float.PositiveInfinity : 50f);

				AssertIndexMatchesBruteForce(view, items, octree, FrustumCuller.Instance);
			}
		}

		[Test]
		public void Cull_Vs_BruteForce_StaticBVH_Seeded()
		{
			for (int seed = 21; seed <= 23; seed++)
			{
				var rng = new Random(seed);

				List<TestCullable> items = RandomItems(
					rng, 300, 60f, MASK_PALETTE, DISTANCE_PALETTE);

				var bvh = BuildBVH(items);

				CullingView view = PerspectiveView(
					new Vector3(NextRange(rng, -20f, 20f), NextRange(rng, -20f, 20f), NextRange(rng, -20f, 20f)),
					yawDegrees: NextRange(rng, -180f, 180f),
					pitchDegrees: NextRange(rng, -60f, 60f),
					far: NextRange(rng, 40f, 120f),
					mask: MASK_PALETTE[rng.Next(MASK_PALETTE.Length)],
					maxDistance: rng.Next(2) == 0 ? float.PositiveInfinity : 50f);

				AssertIndexMatchesBruteForce(view, items, bvh, FrustumCuller.Instance);
			}
		}

		[Test]
		public void DistanceCuller_Vs_BruteForce_Seeded()
		{
			for (int seed = 31; seed <= 32; seed++)
			{
				var rng = new Random(seed);

				List<TestCullable> items = RandomItems(
					rng, 200, 60f, MASK_PALETTE, DISTANCE_PALETTE);

				CullingView view = PerspectiveView(
					Vector3.Zero,
					yawDegrees: NextRange(rng, -180f, 180f),
					mask: MASK_PALETTE[rng.Next(MASK_PALETTE.Length)],
					maxDistance: 50f);

				var visible = new List<TestCullable>();
				var intersecting = new List<TestCullable>();
				var culled = new List<TestCullable>();
				var visitor = MakeCollector(visible, intersecting, culled);

				DistanceCuller.Instance.Cull(in view, items, ref visitor);

				foreach (TestCullable item in items)
				{
					// DistanceCuller ignores frustum/volumes: brute-force
					// against the stripped view.
					CullingView bandView = view.WithoutFrustum();

					ECullClassification expected = BruteForce(in bandView, item);

					ECullClassification actual =
						visible.Contains(item) ? ECullClassification.Visible
						: intersecting.Contains(item) ? ECullClassification.Intersecting
						: ECullClassification.Culled;

					Assert.AreEqual(
						expected,
						actual,
						$"seed {seed}: item at {item.Bounds.Center} mismatch");
				}
			}
		}

		[Test]
		public void Cull_Indexed_NoEnvelope_FallsBackToLinear()
		{
			// No frustum, no view band: the indexed path has no finite
			// envelope and must classify every indexed item.
			var items = new List<TestCullable>
			{
				new TestCullable(new Vector3(0f, 0f, -10f), 1f) { Mask = 1UL << 1 },
				new TestCullable(new Vector3(300f, 0f, 300f), 1f) { Mask = 1UL << 2 },
			};

			var octree = BuildOctree(items);

			CullingView view = new CullingView(Vector3.Zero, 1UL << 2);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			FrustumCuller.Instance.Cull(in view, octree, ref visitor);

			Assert.AreEqual(1, visible.Count);
			Assert.IsTrue(visible.Contains(items[1]));
			Assert.AreEqual(1, culled.Count);
			Assert.IsTrue(culled.Contains(items[0]));
		}

		[Test]
		public void Cull_Indexed_ItemsOutsideEnvelope_AreNotVisited()
		{
			// Candidate contract: items outside the broadphase envelope are
			// implicitly culled and never reported.
			var inside = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			var farAway = new TestCullable(new Vector3(5000f, 0f, 5000f), 1f);

			var items = new List<TestCullable> { inside, farAway };

			var octree = BuildOctree(items);
			var bvh = BuildBVH(items);

			CullingView view = PerspectiveView(Vector3.Zero);

			var visitor = new TypedCountingVisitor();

			FrustumCuller.Instance.Cull<TestCullable, TypedCountingVisitor>(in view, octree, ref visitor);

			Assert.AreEqual(1, visitor.Total, "octree must not visit outside-envelope items");
			Assert.AreEqual(1, visitor.Visible);

			visitor = new TypedCountingVisitor();

			FrustumCuller.Instance.Cull<TestCullable, TypedCountingVisitor>(in view, bvh, ref visitor);

			Assert.AreEqual(1, visitor.Total, "static BVH must not visit outside-envelope items");
			Assert.AreEqual(1, visitor.Visible);
		}

		private static void AssertMatchesBruteForce(
			in CullingView view,
			List<TestCullable> items,
			ICuller culler)
		{
			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			culler.Cull(in view, items, ref visitor);

			AssertPerItem(view, items, visible, intersecting, culled);
		}

		private static void AssertIndexMatchesBruteForce(
			in CullingView view,
			List<TestCullable> items,
			HereticalSolutions.SpacePartitioning.ISpatialIndex<TestCullable, HereticalSolutions.SpacePartitioning.AABB3, Vector3> index,
			ICuller culler)
		{
			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			culler.Cull(in view, index, ref visitor);

			// Candidate contract: every VISITED item must match brute force
			// exactly, and every visited item must actually intersect the
			// broadphase envelope.
			bool envelopeAvailable =
				CullingOps.TryComputeBroadphaseBounds(in view, out HereticalSolutions.SpacePartitioning.AABB3 envelope);

			foreach (TestCullable item in items)
			{
				ECullClassification expected = BruteForce(in view, item);

				bool inVisible = visible.Contains(item);
				bool inIntersecting = intersecting.Contains(item);
				bool inCulled = culled.Contains(item);

				int hits = (inVisible ? 1 : 0) + (inIntersecting ? 1 : 0) + (inCulled ? 1 : 0);

				Assert.LessOrEqual(hits, 1, $"item at {item.Bounds.Center} visited more than once");

				if (hits == 0)
				{
					// Not visited: only legal when outside the envelope
					// (implicitly culled).
					Assert.IsTrue(
						envelopeAvailable,
						$"item at {item.Bounds.Center} not visited though no envelope exists (linear fallback visits everything)");

					Assert.IsFalse(
						item.Bounds.Intersects(in envelope),
						$"item at {item.Bounds.Center} not visited though it intersects the envelope");

					Assert.AreEqual(
						ECullClassification.Culled,
						expected,
						$"item at {item.Bounds.Center} not visited but brute force says {expected}");

					continue;
				}

				ECullClassification actual =
					inVisible ? ECullClassification.Visible
					: inIntersecting ? ECullClassification.Intersecting
					: ECullClassification.Culled;

				Assert.AreEqual(
					expected,
					actual,
					$"item at {item.Bounds.Center} (r {item.Bounds.Size.X * 0.5f}): expected {expected}, got {actual}");

				if (envelopeAvailable && expected != ECullClassification.Culled)
				{
					// Sanity: visible items must have intersected the envelope.
					Assert.IsTrue(
						item.Bounds.Intersects(in envelope),
						$"visible item at {item.Bounds.Center} must intersect the envelope");
				}
			}
		}

		private static void AssertPerItem(
			in CullingView view,
			List<TestCullable> items,
			List<TestCullable> visible,
			List<TestCullable> intersecting,
			List<TestCullable> culled)
		{
			int total = 0;

			foreach (TestCullable item in items)
			{
				ECullClassification expected = BruteForce(in view, item);

				ECullClassification actual =
					visible.Contains(item) ? ECullClassification.Visible
					: intersecting.Contains(item) ? ECullClassification.Intersecting
					: ECullClassification.Culled;

				total += visible.Contains(item) ? 1 : 0;
				total += intersecting.Contains(item) ? 1 : 0;
				total += culled.Contains(item) ? 1 : 0;

				Assert.AreEqual(
					expected,
					actual,
					$"item at {item.Bounds.Center} (r {item.Bounds.Size.X * 0.5f}): expected {expected}, got {actual}");
			}

			Assert.AreEqual(items.Count, total, "linear cull must visit every item exactly once");
		}
	}
}
