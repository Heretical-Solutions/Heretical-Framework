using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Frustum.Tests
{
	[TestFixture]
	public class FrustumMigrationTests
	{
		[Test]
		public void ClosestPoint_SkewedEdge_ReturnsContainedPoint()
		{
			Frustum3 frustum = CreateSkewedFrustum();
			Vector3 point = new Vector3(0.1f, -10f, 0f);

			Vector3 closest = FrustumQueries.ClosestPoint(in frustum, point);

			Assert.IsTrue(FrustumQueries.ContainsPoint(in frustum, closest));
			AssertVector(Vector3.Zero, closest);
		}

		[Test]
		public void ClosestPoint_SkewedEdge_ReturnsTrueMinimumDistance()
		{
			Frustum3 frustum = CreateSkewedFrustum();
			Vector3 point = new Vector3(0.1f, -10f, 0f);

			Vector3 closest = FrustumQueries.ClosestPoint(in frustum, point);

			AssertVector(Vector3.Zero, closest);
			Assert.AreEqual(
				Vector3.Distance(point, Vector3.Zero),
				Vector3.Distance(point, closest),
				1e-5f);
		}

		[Test]
		public void ClosestPoint_SkewedVertex_ReturnsContainedTrueMinimumDistance()
		{
			Frustum3 frustum = CreateSkewedFrustum();
			float inverseSqrt2 = 1f / MathF.Sqrt(2f);
			Vector3 point = new Vector3(inverseSqrt2 - 1f, -inverseSqrt2, -101f);
			Vector3 expected = new Vector3(0f, 0f, -100f);

			Vector3 closest = FrustumQueries.ClosestPoint(in frustum, point);

			Assert.IsTrue(FrustumQueries.ContainsPoint(in frustum, closest));
			AssertVector(expected, closest);
			Assert.AreEqual(
				Vector3.Distance(point, expected),
				Vector3.Distance(point, closest),
				1e-5f);
		}

		[Test]
		public void ClosestPoint_SkewedEdge_DoesNotAllocate()
		{
			Frustum3 frustum = CreateSkewedFrustum();
			Vector3 point = new Vector3(0.1f, -10f, 0f);
			Vector3 closest = FrustumQueries.ClosestPoint(in frustum, point);

			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 32; i++)
			{
				closest = FrustumQueries.ClosestPoint(in frustum, point);
			}
			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(0, allocated);
			AssertVector(Vector3.Zero, closest);
		}

		[Test]
		public void ClosestPoint_DegenerateFrustum_PreservesFallbackBehavior()
		{
			Vector3 point = new Vector3(1f, 2f, 3f);
			Frustum3 everythingInside = Frustum3.EverythingInside;
			Assert.AreEqual(
				point,
				FrustumQueries.ClosestPoint(in everythingInside, point));

			Plane3 invalid = new Plane3(Vector3.Zero, -1f);
			Frustum3 degenerate = new Frustum3(
				invalid, invalid, invalid, invalid, invalid, invalid);
			Assert.AreEqual(
				point,
				FrustumQueries.ClosestPoint(in degenerate, point));
		}

		private static Frustum3 CreateSkewedFrustum()
		{
			float inverseSqrt2 = 1f / MathF.Sqrt(2f);

			return new Frustum3(
				new Plane3(Vector3.UnitX, 0f),
				new Plane3(-Vector3.UnitX, 50f),
				new Plane3(new Vector3(-inverseSqrt2, inverseSqrt2, 0f), 0f),
				new Plane3(-Vector3.UnitY, 100f),
				new Plane3(Vector3.UnitZ, 100f),
				new Plane3(-Vector3.UnitZ, 100f));
		}

		private static void AssertVector(Vector3 expected, Vector3 actual)
		{
			Assert.Less(Vector3.Distance(expected, actual), 1e-5f);
		}
	}
}
