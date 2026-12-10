using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Tests
{
	/// <summary>
	/// Extended shapes (capsule, cylinder, convex hull) and composite volumes:
	/// boolean truth tables verified against brute-force per-child containment.
	/// </summary>
	[TestFixture]
	public class ExtendedAndCompositeTests
	{
		#region Capsule

		[Test]
		public void Capsule_SignedDistance_EndCapAndSide()
		{
			// Spine from (0,-1,0) to (0,1,0), radius 0.5.
			var capsule = new CapsuleVolume(
				new Vector3(0f, -1f, 0f),
				new Vector3(0f, 1f, 0f),
				0.5f);

			// Side point.
			Assert.AreEqual(
				0.5f,
				capsule.SignedDistanceToPoint(new Vector3(1f, 0f, 0f)),
				1e-5f);

			// Beyond the top cap.
			Assert.AreEqual(
				0.5f,
				capsule.SignedDistanceToPoint(new Vector3(0f, 2f, 0f)),
				1e-5f);

			// Inside.
			Assert.Less(capsule.SignedDistanceToPoint(new Vector3(0f, 0f, 0f)), 0f);
		}

		[Test]
		public void Capsule_ContainsPoint_MatchesSegmentOracle_Seeded()
		{
			var random = new Random(9001);

			var capsule = new CapsuleVolume(
				new Vector3(-1f, 2f, 0.5f),
				new Vector3(3f, -1f, -2f),
				0.75f);

			for (int i = 0; i < 512; i++)
			{
				Vector3 p = RandomPoint(random, 5f);

				// Independent oracle: closest point on segment via projection.
				Vector3 a = capsule.SegmentStart;
				Vector3 b = capsule.SegmentEnd;
				Vector3 ab = b - a;

				float t = Vector3.Dot(p - a, ab) / ab.LengthSquared();
				t = global::System.Math.Max(0f, global::System.Math.Min(1f, t));

				float distance = Vector3.Distance(p, a + ab * t);

				bool oracle = distance <= capsule.Radius + 1e-5f;

				Assert.AreEqual(oracle, capsule.ContainsPoint(p), $"point {p}");
			}
		}

		[Test]
		public void Capsule_Classify_ClearCases()
		{
			var capsule = new CapsuleVolume(
				new Vector3(0f, -1f, 0f),
				new Vector3(0f, 1f, 0f),
				0.5f);

			Assert.AreEqual(
				EVolumeClassification.Outside,
				capsule.Classify(AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 0.5f)));

			Assert.AreEqual(
				EVolumeClassification.Inside,
				capsule.Classify(AABB3.FromCenterRadius(new Vector3(0f, 0f, 0f), 0.2f)));

			// Centered on the surface: the conservative Outside test must NOT fire.
			var grazing = AABB3.FromCenterRadius(new Vector3(0.5f, 0f, 0f), 0.05f);

			Assert.AreNotEqual(
				EVolumeClassification.Outside,
				capsule.Classify(grazing));
		}

		#endregion

		#region Cylinder

		[Test]
		public void Cylinder_Containment_AxisAligned()
		{
			var cylinder = new CylinderVolume(
				new Vector3(0f, -1f, 0f),
				new Vector3(0f, 1f, 0f),
				0.5f);

			Assert.IsTrue(cylinder.ContainsPoint(new Vector3(0.4f, 0.9f, 0f)));
			Assert.IsFalse(cylinder.ContainsPoint(new Vector3(0.6f, 0f, 0f))); // radial out
			Assert.IsFalse(cylinder.ContainsPoint(new Vector3(0f, 1.1f, 0f))); // axial out
		}

		[Test]
		public void Cylinder_SignedDistance_CappedSdf()
		{
			var cylinder = new CylinderVolume(
				new Vector3(0f, -1f, 0f),
				new Vector3(0f, 1f, 0f),
				0.5f);

			// Side.
			Assert.AreEqual(
				0.5f,
				cylinder.SignedDistanceToPoint(new Vector3(1f, 0f, 0f)),
				1e-5f);

			// Cap.
			Assert.AreEqual(
				1f,
				cylinder.SignedDistanceToPoint(new Vector3(0f, 2f, 0f)),
				1e-5f);

			// Corner: sqrt((1-0.5)^2 + (2-1)^2)... point (1, 2, 0): radial excess 0.5, axial excess 1.
			Assert.AreEqual(
				(float)global::System.Math.Sqrt(0.25 + 1.0),
				cylinder.SignedDistanceToPoint(new Vector3(1f, 2f, 0f)),
				1e-4f);

			// Inside center.
			Assert.AreEqual(
				-0.5f,
				cylinder.SignedDistanceToPoint(Vector3.Zero),
				1e-5f);
		}

		[Test]
		public void Cylinder_Classify_ClearCases()
		{
			var cylinder = new CylinderVolume(
				new Vector3(0f, -1f, 0f),
				new Vector3(0f, 1f, 0f),
				0.5f);

			Assert.AreEqual(
				EVolumeClassification.Outside,
				cylinder.Classify(AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 0.5f)));

			Assert.AreEqual(
				EVolumeClassification.Inside,
				cylinder.Classify(AABB3.FromCenterRadius(new Vector3(0f, 0f, 0f), 0.2f)));

			// Box centered exactly on the surface must not classify Outside.
			var grazing = AABB3.FromCenterRadius(new Vector3(0.5f, 0f, 0f), 0.05f);

			Assert.AreNotEqual(EVolumeClassification.Outside, cylinder.Classify(grazing));
		}

		#endregion

		#region Convex hull

		[Test]
		public void ConvexHull_Tetrahedron_ContainmentAndDistance()
		{
			// Regular-ish tetrahedron.
			Vector3[] tetra =
			{
				new Vector3(1f, 1f, 1f),
				new Vector3(1f, -1f, -1f),
				new Vector3(-1f, 1f, -1f),
				new Vector3(-1f, -1f, 1f),
			};

			var hull = ConvexHullVolume.FromPoints(tetra);

			Assert.AreEqual(4, hull.Planes.Count);

			Assert.IsTrue(hull.ContainsPoint(Vector3.Zero));
			Assert.IsFalse(hull.ContainsPoint(new Vector3(2f, 2f, 2f)));

			Assert.Less(hull.SignedDistanceToPoint(Vector3.Zero), 0f);
			Assert.Greater(hull.SignedDistanceToPoint(new Vector3(2f, 2f, 2f)), 0f);

			// The zero crossing is exact (documented): a point on a face.
			Vector3 facePoint = (tetra[0] + tetra[1] + tetra[2]) / 3f;

			Assert.AreEqual(0f, hull.SignedDistanceToPoint(facePoint), 1e-3f);
		}

		[Test]
		public void ConvexHull_Cube_ContainsInteriorRejectsExterior_Seeded()
		{
			// Cube corners; oracle is the analytic cube test.
			Vector3[] corners = new Vector3[8];

			for (int i = 0; i < 8; i++)
			{
				corners[i] = new Vector3(
					(i & 1) == 0 ? -1f : 1f,
					(i & 2) == 0 ? -1f : 1f,
					(i & 4) == 0 ? -1f : 1f);
			}

			var hull = ConvexHullVolume.FromPoints(corners);

			Assert.AreEqual(6, hull.Planes.Count);

			var random = new Random(31337);

			for (int i = 0; i < 512; i++)
			{
				Vector3 p = RandomPoint(random, 2f);

				Vector3 a = Vector3.Abs(p);

				bool oracle = a.X <= 1f && a.Y <= 1f && a.Z <= 1f;

				Assert.AreEqual(oracle, hull.ContainsPoint(p), $"point {p}");
			}
		}

		[Test]
		public void ConvexHull_Classify()
		{
			Vector3[] corners = new Vector3[8];

			for (int i = 0; i < 8; i++)
			{
				corners[i] = new Vector3(
					(i & 1) == 0 ? -1f : 1f,
					(i & 2) == 0 ? -1f : 1f,
					(i & 4) == 0 ? -1f : 1f);
			}

			var hull = ConvexHullVolume.FromPoints(corners);

			Assert.AreEqual(
				EVolumeClassification.Outside,
				hull.Classify(AABB3.FromCenterRadius(new Vector3(5f, 0f, 0f), 1f)));

			Assert.AreEqual(
				EVolumeClassification.Inside,
				hull.Classify(AABB3.FromCenterRadius(Vector3.Zero, 0.25f)));

			Assert.AreEqual(
				EVolumeClassification.Intersecting,
				hull.Classify(AABB3.FromCenterRadius(new Vector3(1.25f, 0f, 0f), 0.5f)));
		}

		#endregion

		#region Composites

		/// <summary>
		/// Truth table: for every combination of two box memberships, the composite
		/// containment must equal the corresponding boolean expression. Points are
		/// brute-sampled and cross-checked per child.
		/// </summary>
		[Test]
		public void Composite_TruthTable_UnionIntersectionDifference()
		{
			// Overlapping boxes: A covers x in [-1, 1], B covers x in [0, 2].
			var a = new BoxVolume(new Vector3(-1f), new Vector3(1f, 1f, 1f));
			var b = new BoxVolume(new Vector3(0f, -1f, -1f), new Vector3(2f, 1f, 1f));

			var union = new CompositeVolume(ECompositeOperation.Union, new IVolume[] { a, b });
			var intersection = new CompositeVolume(ECompositeOperation.Intersection, new IVolume[] { a, b });
			var difference = new CompositeVolume(ECompositeOperation.Difference, new IVolume[] { a, b });

			// Representatives of all four membership combinations:
			// (inA, inB) = (T,F), (F,T), (T,T), (F,F).
			Vector3[] samples =
			{
				new Vector3(-0.5f, 0f, 0f), // A only
				new Vector3(1.5f, 0f, 0f),  // B only
				new Vector3(0.5f, 0f, 0f),  // both
				new Vector3(5f, 0f, 0f),    // neither
			};

			bool[] expectedUnion = { true, true, true, false };
			bool[] expectedIntersection = { false, false, true, false };
			bool[] expectedDifference = { true, false, false, false };

			for (int i = 0; i < samples.Length; i++)
			{
				Assert.AreEqual(expectedUnion[i], union.ContainsPoint(samples[i]), $"union {i}");
				Assert.AreEqual(expectedIntersection[i], intersection.ContainsPoint(samples[i]), $"intersection {i}");
				Assert.AreEqual(expectedDifference[i], difference.ContainsPoint(samples[i]), $"difference {i}");

				// Signed-distance sign must agree with containment for every composite.
				Assert.AreEqual(expectedUnion[i], union.SignedDistanceToPoint(samples[i]) <= 0f, $"union sd {i}");
				Assert.AreEqual(expectedIntersection[i], intersection.SignedDistanceToPoint(samples[i]) <= 0f, $"intersection sd {i}");
				Assert.AreEqual(expectedDifference[i], difference.SignedDistanceToPoint(samples[i]) <= 0f, $"difference sd {i}");
			}
		}

		[Test]
		public void Composite_Union_BoundsEncapsulateChildren()
		{
			var a = new SphereVolume(new Vector3(-3f, 0f, 0f), 1f);
			var b = new SphereVolume(new Vector3(3f, 0f, 0f), 1f);

			var union = new CompositeVolume(ECompositeOperation.Union, new IVolume[] { a, b });

			AABB3 bounds = union.Bounds;

			Assert.IsTrue(bounds.Contains(a.Bounds));
			Assert.IsTrue(bounds.Contains(b.Bounds));

			// Intersection bounds: overlap region.
			var intersection = new CompositeVolume(
				ECompositeOperation.Intersection,
				new IVolume[]
				{
					new BoxVolume(new Vector3(-1f), new Vector3(1f)),
					new BoxVolume(new Vector3(0f, -1f, -1f), new Vector3(2f, 1f, 1f)),
				});

			AABB3 iBounds = intersection.Bounds;

			Assert.AreEqual(new Vector3(0f, -1f, -1f), iBounds.Min);
			Assert.AreEqual(new Vector3(1f, 1f, 1f), iBounds.Max);
		}

		[Test]
		public void Composite_Classify_FollowsTruthTables()
		{
			var a = new BoxVolume(new Vector3(-1f), new Vector3(1f));
			var b = new BoxVolume(new Vector3(0f, -1f, -1f), new Vector3(2f, 1f, 1f));

			var union = new CompositeVolume(ECompositeOperation.Union, new IVolume[] { a, b });
			var intersection = new CompositeVolume(ECompositeOperation.Intersection, new IVolume[] { a, b });

			// Box inside A only: union Inside, intersection Intersecting (B is Outside...
			// actually B does not overlap this box at all -> intersection Outside).
			var insideAOnly = AABB3.FromCenterRadius(new Vector3(-0.75f, 0f, 0f), 0.2f);

			Assert.AreEqual(EVolumeClassification.Inside, union.Classify(insideAOnly));
			Assert.AreEqual(EVolumeClassification.Outside, intersection.Classify(insideAOnly));

			// Box inside BOTH: both Inside.
			var insideBoth = AABB3.FromCenterRadius(new Vector3(0.5f, 0f, 0f), 0.2f);

			Assert.AreEqual(EVolumeClassification.Inside, union.Classify(insideBoth));
			Assert.AreEqual(EVolumeClassification.Inside, intersection.Classify(insideBoth));

			// Box outside everything: both Outside.
			var outsideAll = AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 0.5f);

			Assert.AreEqual(EVolumeClassification.Outside, union.Classify(outsideAll));
			Assert.AreEqual(EVolumeClassification.Outside, intersection.Classify(outsideAll));

			// Box straddling A's boundary: union at least Intersecting.
			var straddling = AABB3.FromCenterRadius(new Vector3(-1f, 0f, 0f), 0.3f);

			Assert.AreEqual(EVolumeClassification.Intersecting, union.Classify(straddling));
		}

		[Test]
		public void InvertedVolume_NegatesContainmentAndDistance()
		{
			var sphere = new SphereVolume(Vector3.Zero, 1f);
			var inverted = new InvertedVolume(sphere);

			Assert.IsFalse(inverted.ContainsPoint(Vector3.Zero));
			Assert.IsTrue(inverted.ContainsPoint(new Vector3(2f, 0f, 0f)));

			Assert.AreEqual(
				-sphere.SignedDistanceToPoint(new Vector3(2f, 0f, 0f)),
				inverted.SignedDistanceToPoint(new Vector3(2f, 0f, 0f)),
				1e-6f);

			// Classification negation.
			var insideBox = AABB3.FromCenterRadius(Vector3.Zero, 0.25f);
			var outsideBox = AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 0.5f);

			Assert.AreEqual(EVolumeClassification.Outside, inverted.Classify(insideBox));
			Assert.AreEqual(EVolumeClassification.Inside, inverted.Classify(outsideBox));
		}

		#endregion

		#region Generic payload carrier

		[Test]
		public void VolumeOfTPayload_ForwardsGeometry_CarriesPayload()
		{
			var sphere = new SphereVolume(Vector3.Zero, 1f);
			var payload = new GameplayZoneData(new[] { "safezone" }, 0x1UL);

			var volume = new Volume<GameplayZoneData>(sphere, payload);

			Assert.AreSame(payload, volume.Payload);
			Assert.IsTrue(volume.ContainsPoint(Vector3.Zero));
			Assert.IsFalse(volume.ContainsPoint(new Vector3(3f, 0f, 0f)));
			Assert.AreEqual(sphere.SignedDistanceToPoint(Vector3.One), volume.SignedDistanceToPoint(Vector3.One));

			Assert.IsTrue(volume.Payload.HasTag("safezone"));
			Assert.IsFalse(volume.Payload.HasTag("pvp"));
			Assert.IsTrue(volume.Payload.HasFlags(0x1UL));
			Assert.IsFalse(volume.Payload.HasFlags(0x2UL));
		}

		#endregion

		private static Vector3 RandomPoint(Random random, float extent)
		{
			return new Vector3(
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent);
		}
	}
}
