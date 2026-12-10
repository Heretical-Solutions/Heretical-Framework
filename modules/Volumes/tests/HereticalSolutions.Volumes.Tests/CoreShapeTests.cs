using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Tests
{
	/// <summary>
	/// Core shape math: containment, signed distance, AABB classification.
	/// Randomized checks use seeded generators and independently computed oracles.
	/// </summary>
	[TestFixture]
	public class CoreShapeTests
	{
		#region Sphere

		[Test]
		public void Sphere_ContainsPoint_MatchesRadialOracle_Seeded()
		{
			var sphere = new SphereVolume(new Vector3(1f, -2f, 3f), 2.5f);
			var random = new Random(12345);

			for (int i = 0; i < 512; i++)
			{
				Vector3 p = RandomPoint(random, 8f);

				bool oracle = Vector3.Distance(p, sphere.Center) <= sphere.Radius + 1e-5f;

				Assert.AreEqual(oracle, sphere.ContainsPoint(p), $"point {p}");
			}
		}

		[Test]
		public void Sphere_SignedDistance_Exact()
		{
			var sphere = new SphereVolume(new Vector3(0f, 0f, 0f), 2f);

			Assert.AreEqual(1f, sphere.SignedDistanceToPoint(new Vector3(3f, 0f, 0f)), 1e-5f);
			Assert.AreEqual(-1f, sphere.SignedDistanceToPoint(new Vector3(1f, 0f, 0f)), 1e-5f);
			Assert.AreEqual(0f, sphere.SignedDistanceToPoint(new Vector3(0f, 2f, 0f)), 1e-5f);
		}

		[Test]
		public void Sphere_Classify_OutsideInsideIntersecting()
		{
			var sphere = new SphereVolume(Vector3.Zero, 2f);

			var outside = AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 1f);
			var inside = AABB3.FromCenterRadius(Vector3.Zero, 0.5f);
			var grazing = AABB3.FromCenterRadius(new Vector3(2.5f, 0f, 0f), 1f);

			Assert.AreEqual(EVolumeClassification.Outside, sphere.Classify(outside));
			Assert.AreEqual(EVolumeClassification.Inside, sphere.Classify(inside));
			Assert.AreEqual(EVolumeClassification.Intersecting, sphere.Classify(grazing));
		}

		#endregion

		#region Box

		[Test]
		public void Box_SignedDistance_ExactInsideAndOutside()
		{
			var box = new BoxVolume(new Vector3(-1f), new Vector3(1f));

			// Outside a face.
			Assert.AreEqual(2f, box.SignedDistanceToPoint(new Vector3(3f, 0f, 0f)), 1e-5f);

			// Outside a corner: diagonal offset.
			Assert.AreEqual(
				(float)global::System.Math.Sqrt(3.0),
				box.SignedDistanceToPoint(new Vector3(2f, 2f, 2f)),
				1e-4f);

			// Inside: negative clearance to the nearest face.
			Assert.AreEqual(-0.25f, box.SignedDistanceToPoint(new Vector3(0.75f, 0f, 0f)), 1e-5f);
		}

		[Test]
		public void Box_Classify_Exact()
		{
			var box = new BoxVolume(new Vector3(-1f), new Vector3(1f));

			Assert.AreEqual(
				EVolumeClassification.Outside,
				box.Classify(AABB3.FromCenterRadius(new Vector3(5f, 0f, 0f), 1f)));

			Assert.AreEqual(
				EVolumeClassification.Inside,
				box.Classify(AABB3.FromCenterRadius(Vector3.Zero, 0.5f)));

			Assert.AreEqual(
				EVolumeClassification.Intersecting,
				box.Classify(AABB3.FromCenterRadius(new Vector3(1.5f, 0f, 0f), 1f)));
		}

		#endregion

		#region OBB

		[Test]
		public void Obb_Containment_AndDistance_Rotated90Degrees()
		{
			// Box 2x1x1 (half 1, 0.5, 0.5) rotated 90 degrees about Z: now tall in X<->Y swapped.
			var obb = new ObbVolume(
				Vector3.Zero,
				new Vector3(1f, 0.5f, 0.5f),
				Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)global::System.Math.PI / 2f));

			// Local X (long axis) maps to world Y after the 90-degree Z rotation.
			Assert.IsTrue(obb.ContainsPoint(new Vector3(0f, 0.9f, 0f)));
			Assert.IsFalse(obb.ContainsPoint(new Vector3(0.9f, 0f, 0f)));

			// World (0, 0.9, 0) -> local (0.9, 0, 0): 0.1 inside the long face.
			Assert.AreEqual(
				-0.1f,
				obb.SignedDistanceToPoint(new Vector3(0f, 0.9f, 0f)),
				1e-3f);

			// World (0.9, 0, 0) -> local (0, -0.9, 0): 0.4 outside the short face.
			Assert.AreEqual(
				0.4f,
				obb.SignedDistanceToPoint(new Vector3(0.9f, 0f, 0f)),
				1e-3f);
		}

		[Test]
		public void Obb_ContainsPoint_MatchesLocalOracle_SeededRandomRotations()
		{
			var random = new Random(777);

			for (int shape = 0; shape < 8; shape++)
			{
				var obb = new ObbVolume(
					RandomPoint(random, 3f),
					new Vector3(
						0.25f + (float)random.NextDouble() * 2f,
						0.25f + (float)random.NextDouble() * 2f,
						0.25f + (float)random.NextDouble() * 2f),
					RandomQuaternion(random));

				for (int i = 0; i < 256; i++)
				{
					Vector3 world = obb.Center + RandomPoint(random, 4f);

					Vector3 local = obb.WorldToLocal(world);
					Vector3 a = Vector3.Abs(local);

					bool oracle = a.X <= obb.HalfExtents.X + 1e-4f
						&& a.Y <= obb.HalfExtents.Y + 1e-4f
						&& a.Z <= obb.HalfExtents.Z + 1e-4f;

					Assert.AreEqual(oracle, obb.ContainsPoint(world), $"shape {shape} point {world}");
				}
			}
		}

		[Test]
		public void Obb_Classify_AxisAlignedQueryOnUnrotatedBox_Exact()
		{
			var obb = new ObbVolume(
				Vector3.Zero,
				new Vector3(1f, 1f, 1f),
				Quaternion.Identity);

			Assert.AreEqual(
				EVolumeClassification.Outside,
				obb.Classify(AABB3.FromCenterRadius(new Vector3(5f, 0f, 0f), 1f)));

			Assert.AreEqual(
				EVolumeClassification.Inside,
				obb.Classify(AABB3.FromCenterRadius(Vector3.Zero, 0.5f)));

			Assert.AreEqual(
				EVolumeClassification.Intersecting,
				obb.Classify(AABB3.FromCenterRadius(new Vector3(1.5f, 0f, 0f), 1f)));
		}

		[Test]
		public void Obb_Classify_ContainingQueryBox_IsInside_EvenRotated()
		{
			// Rotated box; a query box fully inside the (world-space) OBB must classify
			// Inside despite the conservative local-AABB over-approximation.
			var obb = new ObbVolume(
				Vector3.Zero,
				new Vector3(2f, 2f, 2f),
				Quaternion.CreateFromAxisAngle(
					Vector3.Normalize(new Vector3(1f, 1f, 0f)),
					0.7f));

			var tiny = AABB3.FromCenterRadius(Vector3.Zero, 0.25f);

			Assert.AreEqual(EVolumeClassification.Inside, obb.Classify(tiny));
		}

		#endregion

		#region Plane

		[Test]
		public void Plane_HalfSpace_ContainmentAndDistance()
		{
			var plane = new PlaneVolume(Vector3.UnitY, new Vector3(0f, 2f, 0f));

			Assert.IsTrue(plane.ContainsPoint(new Vector3(100f, 1f, -50f)));
			Assert.IsFalse(plane.ContainsPoint(new Vector3(0f, 3f, 0f)));

			Assert.AreEqual(-1f, plane.SignedDistanceToPoint(new Vector3(0f, 1f, 0f)), 1e-5f);
			Assert.AreEqual(3f, plane.SignedDistanceToPoint(new Vector3(0f, 5f, 0f)), 1e-5f);
		}

		[Test]
		public void Plane_Classify()
		{
			var plane = new PlaneVolume(Vector3.UnitY, Vector3.Zero);

			Assert.AreEqual(
				EVolumeClassification.Inside,
				plane.Classify(AABB3.FromCenterRadius(new Vector3(0f, -5f, 0f), 1f)));

			Assert.AreEqual(
				EVolumeClassification.Outside,
				plane.Classify(AABB3.FromCenterRadius(new Vector3(0f, 5f, 0f), 1f)));

			Assert.AreEqual(
				EVolumeClassification.Intersecting,
				plane.Classify(AABB3.FromCenterRadius(Vector3.Zero, 1f)));
		}

		#endregion

		#region Instance transform

		[Test]
		public void Instance_TransformedSphere_ContainmentMatchesWorldOracle()
		{
			var shape = new SphereVolume(Vector3.Zero, 1f);

			var instance = new VolumeInstance(
				shape,
				null,
				0,
				new Vector3(5f, 0f, 0f),
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.9f),
				2f);

			Assert.IsTrue(instance.ContainsPoint(new Vector3(6.5f, 0f, 0f)));
			Assert.IsFalse(instance.ContainsPoint(new Vector3(7.5f, 0f, 0f)));

			Assert.AreEqual(
				1f,
				instance.SignedDistanceToPoint(new Vector3(8f, 0f, 0f)),
				1e-3f); // |8-5| - 1*2 = 1
		}

		[Test]
		public void Instance_WorldBounds_ContainsAllContainedSamples_Seeded()
		{
			var random = new Random(4242);

			for (int shape = 0; shape < 6; shape++)
			{
				var obb = new ObbVolume(
					RandomPoint(random, 2f),
					new Vector3(
						0.5f + (float)random.NextDouble(),
						0.5f + (float)random.NextDouble(),
						0.5f + (float)random.NextDouble()),
					RandomQuaternion(random));

				var instance = new VolumeInstance(
					obb,
					null,
					0,
					RandomPoint(random, 5f),
					RandomQuaternion(random),
					0.5f + (float)random.NextDouble() * 2f);

				AABB3 bounds = instance.GetWorldBounds();

				for (int i = 0; i < 256; i++)
				{
					Vector3 p = instance.Position + RandomPoint(random, 4f);

					if (instance.ContainsPoint(p))
						Assert.IsTrue(bounds.Contains(p), $"shape {shape} point {p}");
				}
			}
		}

		#endregion

		private static Vector3 RandomPoint(Random random, float extent)
		{
			return new Vector3(
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent);
		}

		private static Quaternion RandomQuaternion(Random random)
		{
			Vector3 axis;

			do
			{
				axis = RandomPoint(random, 1f);
			}
			while (axis.LengthSquared() < 1e-4f);

			return Quaternion.CreateFromAxisAngle(
				Vector3.Normalize(axis),
				(float)random.NextDouble() * (float)global::System.Math.PI * 2f);
		}
	}
}
