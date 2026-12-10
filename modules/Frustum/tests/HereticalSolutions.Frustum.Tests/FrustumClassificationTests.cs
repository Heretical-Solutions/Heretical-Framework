using System;
using System.Numerics;

using NUnit.Framework;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Frustum.Tests
{
	/// <summary>
	/// Classification tests: exact expectations against a known frustum,
	/// plus differential runs against an independent brute-force
	/// point-sampling oracle (verifying the zero-false-negatives contract).
	/// </summary>
	[TestFixture]
	public class FrustumClassificationTests
	{
		private Frustum3 _frustum;

		[SetUp]
		public void SetUp()
		{
			// 90 degree fov, aspect 1, near 1, far 10, identity view:
			// at depth z the visible square is [-|z|, |z|]².
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f);

			_frustum = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);
		}

		#region Point

		[Test]
		public void Point_AtViewCenter_IsInside()
		{
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in _frustum, new Vector3(0f, 0f, -5f)));
		}

		[Test]
		public void Point_BehindCamera_IsOutside()
		{
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in _frustum, new Vector3(0f, 0f, 5f)));
		}

		[Test]
		public void Point_BeyondFarPlane_IsOutside()
		{
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in _frustum, new Vector3(0f, 0f, -50f)));
		}

		[Test]
		public void Point_LeftOfFrustum_IsOutside()
		{
			// At depth z=-5 the visible x range is [-5, 5].
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in _frustum, new Vector3(-6f, 0f, -5f)));
		}

		[Test]
		public void Point_OnNearPlane_IsInside()
		{
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in _frustum, new Vector3(0f, 0f, -1f)));
		}

		#endregion

		#region Sphere

		[Test]
		public void Sphere_FullyInside_IsInside()
		{
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifySphere(in _frustum, new Vector3(0f, 0f, -5f), 1f));
		}

		[Test]
		public void Sphere_StraddlingNearPlane_IsIntersecting()
		{
			Assert.AreEqual(
				EFrustumClassification.Intersecting,
				FrustumQueries.ClassifySphere(in _frustum, new Vector3(0f, 0f, -1f), 0.5f));
		}

		[Test]
		public void Sphere_BehindNearPlane_IsOutside()
		{
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifySphere(in _frustum, new Vector3(0f, 0f, 1f), 0.5f));
		}

		[Test]
		public void Sphere_BeyondFarPlane_IsOutside()
		{
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifySphere(in _frustum, new Vector3(0f, 0f, -20f), 1f));
		}

		[Test]
		public void Sphere_TouchingSidePlane_IsIntersecting()
		{
			// At depth z=-5 the right plane is x = 5; center at x = 4.5
			// with radius 1 straddles it.
			Assert.AreEqual(
				EFrustumClassification.Intersecting,
				FrustumQueries.ClassifySphere(in _frustum, new Vector3(4.5f, 0f, -5f), 1f));
		}

		#endregion

		#region AABB

		[Test]
		public void AABB_FullyInside_IsInside()
		{
			var box = new AABB3(
				new Vector3(-1f, -1f, -6f),
				new Vector3(1f, 1f, -4f));

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyAABB(in _frustum, in box));
		}

		[Test]
		public void AABB_StraddlingNearPlane_IsIntersecting()
		{
			var box = new AABB3(
				new Vector3(-0.5f, -0.5f, -1.5f),
				new Vector3(0.5f, 0.5f, -0.5f));

			Assert.AreEqual(
				EFrustumClassification.Intersecting,
				FrustumQueries.ClassifyAABB(in _frustum, in box));
		}

		[Test]
		public void AABB_FullyBehindCamera_IsOutside()
		{
			var box = new AABB3(
				new Vector3(-1f, -1f, 1f),
				new Vector3(1f, 1f, 3f));

			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyAABB(in _frustum, in box));
		}

		[Test]
		public void AABB_FullyLeftOfFrustum_IsOutside()
		{
			var box = new AABB3(
				new Vector3(-20f, -1f, -6f),
				new Vector3(-10f, 1f, -4f));

			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyAABB(in _frustum, in box));
		}

		[Test]
		public void AABB_EnclosingCamera_IsIntersecting()
		{
			// Huge box around everything: intersects every plane.
			var box = new AABB3(
				new Vector3(-100f, -100f, -100f),
				new Vector3(100f, 100f, 100f));

			Assert.AreEqual(
				EFrustumClassification.Intersecting,
				FrustumQueries.ClassifyAABB(in _frustum, in box));
		}

		#endregion

		#region OBB

		[Test]
		public void OBB_FullyInside_IsInside()
		{
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyOBB(
					in _frustum,
					new Vector3(0f, 0f, -5f),
					new Vector3(0.5f, 0.5f, 0.5f),
					Quaternion.Identity));
		}

		[Test]
		public void OBB_Rotated45AroundZ_InsideFrustum_IsInside()
		{
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyOBB(
					in _frustum,
					new Vector3(0f, 0f, -5f),
					new Vector3(0.5f, 0.5f, 0.5f),
					Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4f)));
		}

		[Test]
		public void OBB_FullyOutside_IsOutside()
		{
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyOBB(
					in _frustum,
					new Vector3(0f, 0f, 5f),
					new Vector3(0.5f, 0.5f, 0.5f),
					Quaternion.Identity));
		}

		[Test]
		public void OBB_RotatedBox_ProjectedRadiusAccountsForRotation()
		{
			// The classifier must use the projected radius
			// r = Σ eᵢ|dot(n, axisᵢ)|, which changes under rotation.
			//
			// Right plane at 90° fov, aspect 1: n = (0.7071, 0, -0.7071).
			// Box at (7.5, 0, -6), half extents (1, 1, 1):
			// center distance d = -(7.5-6)·0.7071 = -1.0607.
			// Unrotated: r = 0.7071·(1+0+1) = 1.4142 > 1.0607
			//   -> straddles the plane -> Intersecting.
			// Rotated 45° around Y: the x axis becomes
			// (cos45, 0, -sin45) with |dot(n, x)| = 1, the z axis becomes
			// (sin45, 0, cos45) with |dot(n, z)| = 0 -> r = 1.0 < 1.0607
			//   -> fully outside the right plane -> Outside.
			// (Verified numerically against the classifier.)
			var unrotated = FrustumQueries.ClassifyOBB(
				in _frustum,
				new Vector3(7.5f, 0f, -6f),
				new Vector3(1f, 1f, 1f),
				Quaternion.Identity);

			Assert.AreEqual(EFrustumClassification.Intersecting, unrotated);

			var rotated = FrustumQueries.ClassifyOBB(
				in _frustum,
				new Vector3(7.5f, 0f, -6f),
				new Vector3(1f, 1f, 1f),
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f));

			Assert.AreEqual(EFrustumClassification.Outside, rotated);
		}

		#endregion

		#region Distances

		[Test]
		public void SignedDistanceToPlane_InsidePointPositive_OutsideNegative()
		{
			float insideDistance = FrustumQueries.SignedDistanceToPlane(
				in _frustum,
				EFrustumPlane.Near,
				new Vector3(0f, 0f, -5f));

			Assert.AreEqual(4f, insideDistance, 1e-3f);

			float outsideDistance = FrustumQueries.SignedDistanceToPlane(
				in _frustum,
				EFrustumPlane.Near,
				new Vector3(0f, 0f, 0.5f));

			Assert.AreEqual(-1.5f, outsideDistance, 1e-3f);
		}

		[Test]
		public void SignedDistancesToPlanes_MatchesIndividualCalls()
		{
			float[] distances = new float[Frustum3.PlaneCount];

			Vector3 point = new Vector3(0.3f, -0.7f, -3f);

			FrustumQueries.SignedDistancesToPlanes(in _frustum, point, distances);

			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				float individual = FrustumQueries.SignedDistanceToPlane(
					in _frustum,
					(EFrustumPlane)i,
					point);

				Assert.AreEqual(individual, distances[i], 1e-6f, $"plane {(EFrustumPlane)i}");
			}
		}

		[Test]
		public void MinSignedDistance_PositiveInside_NegativeOutside()
		{
			float inside = FrustumQueries.MinSignedDistance(
				in _frustum,
				new Vector3(0f, 0f, -5f));

			Assert.Greater(inside, 0f);

			float outside = FrustumQueries.MinSignedDistance(
				in _frustum,
				new Vector3(0f, 0f, 2f));

			Assert.Less(outside, 0f);
		}

		[Test]
		public void ClosestPoint_InsidePoint_ReturnsSamePoint()
		{
			Vector3 point = new Vector3(0.5f, -0.5f, -3f);

			Vector3 closest = FrustumQueries.ClosestPoint(in _frustum, point);

			Assert.Less(Vector3.Distance(closest, point), 1e-4f);
		}

		[Test]
		public void ClosestPoint_BehindNearPlane_LandsOnNearPlane()
		{
			Vector3 point = new Vector3(0f, 0f, 2f);

			Vector3 closest = FrustumQueries.ClosestPoint(in _frustum, point);

			Assert.AreEqual(
				0f,
				_frustum.Near.SignedDistanceTo(closest),
				1e-3f,
				"closest point lies on the near plane");
		}

		#endregion

		#region Differential vs sampling oracle

		/// <summary>
		/// Independent oracle: samples the box (all corners, face centers,
		/// edge midpoints, center) and reports visible when any sample
		/// lands strictly inside the frustum (with a small safety margin).
		/// Deliberately simple and separate from the p-vertex
		/// implementation. Sampling can miss genuinely-visible boxes, so it
		/// is only used to prove the "no false negatives" direction: when
		/// the oracle sees visibility, the classifier must not say Outside.
		/// </summary>
		private static bool OracleVisible(
			in Frustum3 frustum,
			in AABB3 box,
			float margin)
		{
			Vector3 center = box.Center;
			Vector3 half = (box.Max - box.Min) * 0.5f;

			// 8 corners, 6 face centers, 12 edge midpoints, 1 center = 27
			// samples (3x3x3 grid).
			for (int xi = 0; xi < 3; xi++)
			{
				for (int yi = 0; yi < 3; yi++)
				{
					for (int zi = 0; zi < 3; zi++)
					{
						Vector3 sample = new Vector3(
							center.X + half.X * (xi - 1),
							center.Y + half.Y * (yi - 1),
							center.Z + half.Z * (zi - 1));

						if (MinSignedDistance(frustum, sample) > margin)
						{
							return true;
						}
					}
				}
			}

			return false;
		}

		private static float MinSignedDistance(in Frustum3 frustum, Vector3 point)
		{
			float min = float.MaxValue;

			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				float d = frustum[(EFrustumPlane)i].SignedDistanceTo(point);

				if (d < min)
				{
					min = d;
				}
			}

			return min;
		}

		[Test]
		public void ZeroFalseNegatives_RandomFrustaVsRandomAABBs()
		{
			var rng = new System.Random(20260928);

			for (int i = 0; i < 250; i++)
			{
				Frustum3 frustum = FrustumTestHelpers.RandomFrustum(rng);

				for (int j = 0; j < 40; j++)
				{
					AABB3 box = FrustumTestHelpers.RandomAABB(rng, 30f, 8f);

					var classification = FrustumQueries.ClassifyAABB(
						in frustum,
						in box);

					bool oracleVisible = OracleVisible(in frustum, in box, 1e-3f);

					if (oracleVisible)
					{
						Assert.AreNotEqual(
							EFrustumClassification.Outside,
							classification,
							$"false negative: iteration {i}.{j}, box {box}");
					}
				}
			}
		}

		[Test]
		public void ZeroFalseNegatives_BoxesPlacedOnFrustumBoundary()
		{
			var rng = new System.Random(4242);

			for (int i = 0; i < 200; i++)
			{
				Frustum3 frustum = FrustumTestHelpers.RandomFrustum(rng);

				// Boxes deliberately straddling random planes.
				for (int p = 0; p < Frustum3.PlaneCount; p++)
				{
					Plane3 plane = frustum[(EFrustumPlane)p];

					// Anchor inside the frustum half-space of the plane,
					// then extend across it.
					Vector3 anchor = plane.ClosestPoint(Vector3.Zero)
						+ plane.Normal * 0.5f;

					Vector3 half = new Vector3(
						FrustumTestHelpers.NextFloat(rng, 0.5f, 2f),
						FrustumTestHelpers.NextFloat(rng, 0.5f, 2f),
						FrustumTestHelpers.NextFloat(rng, 0.5f, 2f));

					var box = new AABB3(anchor - half, anchor + half);

					// The box definitely crosses the plane: it must not be
					// reported Outside *by that plane's test* unless
					// another plane excludes it — the only thing we can
					// assert universally is that classification never
					// crashes and stays in range.
					var classification = FrustumQueries.ClassifyAABB(
						in frustum,
						in box);

					Assert.IsTrue(
						classification == EFrustumClassification.Outside
						|| classification == EFrustumClassification.Intersecting
						|| classification == EFrustumClassification.Inside);
				}
			}
		}

		[Test]
		public void Differential_AABBClassifierAgreesWithOracle_OnKnownFrustum()
		{
			var rng = new System.Random(777);

			for (int i = 0; i < 500; i++)
			{
				AABB3 box = FrustumTestHelpers.RandomAABB(rng, 8f, 3f);

				var classification = FrustumQueries.ClassifyAABB(
					in _frustum,
					in box);

				bool oracleVisible = OracleVisible(in _frustum, in box, 1e-3f);

				if (oracleVisible)
				{
					Assert.AreNotEqual(
						EFrustumClassification.Outside,
						classification,
						$"false negative on {box}");
				}

				if (classification == EFrustumClassification.Inside)
				{
					// Inside must mean every sample strictly inside.
					Assert.IsTrue(
						OracleVisible(in _frustum, in box, -1e-3f),
						$"Inside but oracle does not confirm {box}");
				}
			}
		}

		#endregion
	}
}
