using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

using NUnit.Framework;

using static HereticalSolutions.Culling.Tests.CullingTestHelpers;

namespace HereticalSolutions.Culling.Tests
{
	[TestFixture]
	public class FrustumCullerTests
	{
		private static FrustumCuller Culler => FrustumCuller.Instance;

		[Test]
		public void Cull_ItemFullyInside_IsVisible()
		{
			CullingView view = PerspectiveView(Vector3.Zero);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(1, visible.Count);
			Assert.AreEqual(0, intersecting.Count);
			Assert.AreEqual(0, culled.Count);
		}

		[Test]
		public void Cull_ItemBehindCamera_IsCulled()
		{
			CullingView view = PerspectiveView(Vector3.Zero);

			var item = new TestCullable(new Vector3(0f, 0f, 10f), 1f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(0, intersecting.Count);
			Assert.AreEqual(1, culled.Count);
		}

		[Test]
		public void Cull_ItemStraddlingSidePlane_IsIntersecting()
		{
			CullingView view = PerspectiveView(Vector3.Zero, fovYDegrees: 60f, aspect: 1f);

			// 60° FOV at distance 10: half-width = tan(30°) * 10 ≈ 5.77.
			// Box centered at x = 5.77 with radius 2 crosses the side plane.
			var item = new TestCullable(new Vector3(5.77f, 0f, -10f), 2f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(1, intersecting.Count);
			Assert.AreEqual(0, culled.Count);
		}

		[Test]
		public void Cull_MixedSet_ClassifiesEachItem()
		{
			CullingView view = PerspectiveView(Vector3.Zero);

			var inside = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			var behind = new TestCullable(new Vector3(0f, 0f, 10f), 1f);
			var crossing = new TestCullable(new Vector3(5.77f, 0f, -10f), 2f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(
				in view,
				new TestCullable[] { inside, behind, crossing },
				ref visitor);

			Assert.AreEqual(1, visible.Count);
			Assert.IsTrue(visible.Contains(inside));
			Assert.AreEqual(1, intersecting.Count);
			Assert.IsTrue(intersecting.Contains(crossing));
			Assert.AreEqual(1, culled.Count);
			Assert.IsTrue(culled.Contains(behind));
		}

		[Test]
		public void Cull_MaskMismatch_IsCulled()
		{
			CullingView view = PerspectiveView(Vector3.Zero, mask: 0b0010);

			var match = new TestCullable(new Vector3(0f, 0f, -10f), 1f) { Mask = 0b0010 };
			var mismatch = new TestCullable(new Vector3(0f, 0f, -10f), 1f) { Mask = 0b0001 };
			var multi = new TestCullable(new Vector3(0f, 0f, -10f), 1f) { Mask = 0b0110 };

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { match, mismatch, multi }, ref visitor);

			Assert.AreEqual(2, visible.Count);
			Assert.IsTrue(visible.Contains(match));
			Assert.IsTrue(visible.Contains(multi));
			Assert.AreEqual(1, culled.Count);
			Assert.IsTrue(culled.Contains(mismatch));
		}

		[Test]
		public void Cull_ZeroViewMask_CullsEverything()
		{
			CullingView view = PerspectiveView(Vector3.Zero, mask: 0UL);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(1, culled.Count);
		}

		[Test]
		public void Cull_ViewBandExcludes_IsCulled()
		{
			// No frustum: pure band test.
			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 10f)
				.WithoutFrustum();

			var near = new TestCullable(new Vector3(0f, 0f, -5f), 1f);
			var far = new TestCullable(new Vector3(0f, 0f, -20f), 1f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { near, far }, ref visitor);

			Assert.AreEqual(1, visible.Count);
			Assert.IsTrue(visible.Contains(near));
			Assert.AreEqual(1, culled.Count);
			Assert.IsTrue(culled.Contains(far));
		}

		[Test]
		public void Cull_ItemBandExcludes_IsCulled()
		{
			CullingView view = PerspectiveView(Vector3.Zero);

			var item = new TestCullable(new Vector3(0f, 0f, -20f), 1f)
			{
				MaxDistance = 10f,
			};

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(1, culled.Count);
		}

		[Test]
		public void Cull_ItemBandOverridesViewBand_SmallerWins()
		{
			// View band 100, item band 10, item at distance 20 -> culled.
			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 100f)
				.WithoutFrustum();

			var item = new TestCullable(new Vector3(0f, 0f, -20f), 1f)
			{
				MaxDistance = 10f,
			};

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(1, culled.Count);
		}

		[Test]
		public void Cull_InfiniteItemBand_WithinViewBand_IsVisible()
		{
			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 100f)
				.WithoutFrustum();

			var item = new TestCullable(new Vector3(0f, 0f, -50f), 1f)
			{
				MaxDistance = float.PositiveInfinity,
			};

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(1, visible.Count);
		}

		[Test]
		public void Cull_ItemInsideVolume_IsVisible()
		{
			var zone = new BoxVolume(
				new Vector3(-30f, -30f, -30f),
				new Vector3(30f, 30f, 30f));

			CullingView view = PerspectiveView(
				Vector3.Zero,
				volumes: new IVolume[] { zone });

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(1, visible.Count);
		}

		[Test]
		public void Cull_ItemOutsideVolume_IsCulled()
		{
			var zone = new BoxVolume(
				new Vector3(-5f, -5f, -15f),
				new Vector3(5f, 5f, -5f));

			CullingView view = PerspectiveView(
				Vector3.Zero,
				volumes: new IVolume[] { zone });

			// Inside the frustum but well outside the volume.
			var item = new TestCullable(new Vector3(40f, 0f, -10f), 1f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(1, culled.Count);
		}

		[Test]
		public void Cull_ItemCrossingVolumeBoundary_IsIntersecting()
		{
			var zone = new BoxVolume(
				new Vector3(-5f, -5f, -15f),
				new Vector3(5f, 5f, -5f));

			CullingView view = PerspectiveView(
				Vector3.Zero,
				volumes: new IVolume[] { zone });

			// Half inside the zone, half outside; fully inside the frustum.
			var item = new TestCullable(new Vector3(5f, 0f, -10f), 2f);

			var visible = new List<TestCullable>();
			var intersecting = new List<TestCullable>();
			var culled = new List<TestCullable>();
			var visitor = MakeCollector(visible, intersecting, culled);

			Culler.Cull(in view, new TestCullable[] { item }, ref visitor);

			Assert.AreEqual(0, visible.Count);
			Assert.AreEqual(1, intersecting.Count);
			Assert.AreEqual(0, culled.Count);
		}

		[Test]
		public void Cull_EmptyList_VisitsNothing()
		{
			CullingView view = PerspectiveView(Vector3.Zero);

			var visitor = new CountingVisitor();

			Culler.Cull<ICullable, CountingVisitor>(
				in view,
				new ICullable[0],
				ref visitor);

			Assert.AreEqual(0, visitor.Total);
		}

		[Test]
		public void Cull_VisitorEarlyOut_Stops()
		{
			CullingView view = PerspectiveView(Vector3.Zero);

			var items = new TestCullable[]
			{
				new TestCullable(new Vector3(0f, 0f, -10f), 1f),
				new TestCullable(new Vector3(0f, 0f, -12f), 1f),
				new TestCullable(new Vector3(0f, 0f, -14f), 1f),
			};

			var visitor = new StopAfterOneVisitor();

			Culler.Cull(in view, items, ref visitor);

			Assert.AreEqual(1, visitor.Count);
		}

		private struct StopAfterOneVisitor : ICullVisitor<TestCullable>
		{
			public int Count;

			public bool Visit(TestCullable item, ECullClassification classification)
			{
				Count++;
				return false;
			}
		}

		[Test]
		public void Cull_NoFrustumNoBand_Linear_VisitsAll()
		{
			CullingView view = CullingView.Everything;

			ICullable a = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			ICullable b = new TestCullable(new Vector3(500f, 0f, 500f), 1f);

			var visitor = new CountingVisitor();

			Culler.Cull<ICullable, CountingVisitor>(
				in view,
				new ICullable[] { a, b },
				ref visitor);

			Assert.AreEqual(2, visitor.Total);
			Assert.AreEqual(2, visitor.Visible);
		}
	}
}
