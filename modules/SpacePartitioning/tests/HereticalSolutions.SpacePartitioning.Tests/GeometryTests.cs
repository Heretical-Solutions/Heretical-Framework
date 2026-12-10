using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class GeometryTests
	{
		[Test]
		public void AABB2_Constructor_RejectsInvertedMinMax()
		{
			Assert.Throws<System.ArgumentException>(
				() => new AABB2(new Vector2(5f, 0f), new Vector2(0f, 5f)));
		}

		[Test]
		public void AABB2_Intersects_BoundaryInclusive()
		{
			// Touching edges count as intersecting (regression: legacy S4).
			var a = new AABB2(new Vector2(0f, 0f), new Vector2(1f, 1f));
			var b = new AABB2(new Vector2(1f, 0f), new Vector2(2f, 1f));

			Assert.IsTrue(a.Intersects(b));
		}

		[Test]
		public void AABB2_Contains_Encapsulate_Expanded()
		{
			var a = new AABB2(new Vector2(0f, 0f), new Vector2(2f, 2f));
			var b = new AABB2(new Vector2(1f, 1f), new Vector2(3f, 3f));

			Assert.IsFalse(a.Contains(b));

			var e = a.Encapsulate(b);

			Assert.IsTrue(e.Contains(b));
			Assert.IsTrue(e.Contains(a));

			var x = a.Expanded(1f);

			Assert.AreEqual(new Vector2(-1f, -1f), x.Min);
			Assert.AreEqual(new Vector2(3f, 3f), x.Max);
		}

		[Test]
		public void AABB2_RayIntersect_SlabTest()
		{
			var box = new AABB2(new Vector2(0f, 0f), new Vector2(2f, 2f));

			Assert.IsTrue(box.RayIntersect(new Vector2(-1f, 1f), new Vector2(1f, 0f), out float t));
			Assert.AreEqual(1f, t, 1e-5f);

			Assert.IsFalse(box.RayIntersect(new Vector2(-1f, 3f), new Vector2(1f, 0f), out _));

			// Ray starting inside: entry t == 0.
			Assert.IsTrue(box.RayIntersect(new Vector2(1f, 1f), new Vector2(0f, 1f), out float tInside));
			Assert.AreEqual(0f, tInside, 1e-5f);

			// Ray parallel outside the slab misses.
			Assert.IsFalse(box.RayIntersect(new Vector2(-1f, 5f), new Vector2(1f, 0f), out _));
		}

		[Test]
		public void AABB3_RayIntersect_SlabTest()
		{
			var box = new AABB3(Vector3.Zero, new Vector3(2f, 2f, 2f));

			Assert.IsTrue(box.RayIntersect(new Vector3(-1f, 1f, 1f), Vector3.UnitX, out float t));
			Assert.AreEqual(1f, t, 1e-5f);

			Assert.IsFalse(box.RayIntersect(new Vector3(-1f, 1f, 5f), Vector3.UnitX, out _));
		}

		[Test]
		public void AABB3_SurfaceArea_AABB2_Perimeter()
		{
			var box3 = new AABB3(Vector3.Zero, new Vector3(1f, 2f, 3f));
			Assert.AreEqual(22f, box3.SurfaceArea, 1e-5f);

			var box2 = new AABB2(Vector2.Zero, new Vector2(3f, 4f));
			Assert.AreEqual(14f, box2.Perimeter, 1e-5f);
		}

		[Test]
		public void Ops_LongestAxis_WithComponent()
		{
			var ops2 = new AABB2Ops();
			var ops3 = new AABB3Ops();

			var b2 = new AABB2(Vector2.Zero, new Vector2(10f, 3f));
			Assert.AreEqual(0, ops2.LongestAxis(b2));

			var b3 = new AABB3(Vector3.Zero, new Vector3(1f, 9f, 2f));
			Assert.AreEqual(1, ops3.LongestAxis(b3));

			Assert.AreEqual(new Vector2(5f, 7f), ops2.WithComponent(new Vector2(1f, 7f), 0, 5f));
			Assert.AreEqual(new Vector3(1f, 4f, 3f), ops3.WithComponent(new Vector3(1f, 2f, 3f), 1, 4f));
		}
	}
}
