using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Frustum.Tests
{
	/// <summary>
	/// Operation tests: corners, transform, intersection/union, depth
	/// splits, oblique near-plane clipping.
	/// </summary>
	[TestFixture]
	public class FrustumOperationsTests
	{
		private Frustum3 _frustum;

		// 90 degree fov, aspect 1, near 1, far 10, identity view.
		private const float NEAR = 1f;
		private const float FAR = 10f;

		[SetUp]
		public void SetUp()
		{
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveVP(90f, 1f, NEAR, FAR);

			_frustum = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);
		}

		private static Vector3[] GetCorners(in Frustum3 frustum)
		{
			var corners = new Vector3[Frustum3.CornerCount];

			FrustumOperations.TryGetCorners(in frustum, corners);

			return corners;
		}

		#region Corners

		[Test]
		public void Corners_Perspective_MatchHandComputedPositions()
		{
			var corners = new Vector3[Frustum3.CornerCount];

			Assert.IsTrue(FrustumOperations.TryGetCorners(in _frustum, corners));

			// 90 degree fov, aspect 1: at depth d the visible square is
			// [-d, d]². Order: 0..3 near (LB, RB, RT, LT), 4..7 far.
			Assert.Less(
				Vector3.Distance(corners[0], new Vector3(-NEAR, -NEAR, -NEAR)), 1e-2f, "corner 0");

			Assert.Less(
				Vector3.Distance(corners[1], new Vector3(NEAR, -NEAR, -NEAR)), 1e-2f, "corner 1");

			Assert.Less(
				Vector3.Distance(corners[2], new Vector3(NEAR, NEAR, -NEAR)), 1e-2f, "corner 2");

			Assert.Less(
				Vector3.Distance(corners[3], new Vector3(-NEAR, NEAR, -NEAR)), 1e-2f, "corner 3");

			Assert.Less(
				Vector3.Distance(corners[4], new Vector3(-FAR, -FAR, -FAR)), 1e-1f, "corner 4");

			Assert.Less(
				Vector3.Distance(corners[7], new Vector3(-FAR, FAR, -FAR)), 1e-1f, "corner 7");
		}

		[Test]
		public void Corners_Orthographic_AllInsideFrustum()
		{
			Matrix4x4 vp = FrustumTestHelpers.OrthographicVP(4f, 2f, 0.5f, 50f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			var corners = new Vector3[Frustum3.CornerCount];

			Assert.IsTrue(FrustumOperations.TryGetCorners(in f, corners));

			// x in [-2, 2], y in [-1, 1], z in [-0.5, -50].
			Assert.Less(
				Vector3.Distance(corners[0], new Vector3(-2f, -1f, -0.5f)), 1e-2f, "corner 0");

			Assert.Less(
				Vector3.Distance(corners[5], new Vector3(2f, -1f, -50f)), 1e-1f, "corner 5");

			foreach (Vector3 corner in corners)
			{
				Assert.AreEqual(
					EFrustumClassification.Inside,
					FrustumQueries.ClassifyPoint(in f, corner),
					$"corner {corner} inside");
			}
		}

		[Test]
		public void Corners_EveryCornerLiesOnItsThreePlanes()
		{
			var corners = new Vector3[Frustum3.CornerCount];

			Assert.IsTrue(FrustumOperations.TryGetCorners(in _frustum, corners));

			// Corner 0: near + bottom + left.
			Assert.AreEqual(0f, _frustum.Near.SignedDistanceTo(corners[0]), 1e-2f);
			Assert.AreEqual(0f, _frustum.Bottom.SignedDistanceTo(corners[0]), 1e-2f);
			Assert.AreEqual(0f, _frustum.Left.SignedDistanceTo(corners[0]), 1e-2f);

			// Corner 6: far + top + right.
			Assert.AreEqual(0f, _frustum.Far.SignedDistanceTo(corners[6]), 1e-2f);
			Assert.AreEqual(0f, _frustum.Top.SignedDistanceTo(corners[6]), 1e-2f);
			Assert.AreEqual(0f, _frustum.Right.SignedDistanceTo(corners[6]), 1e-2f);
		}

		[Test]
		public void IntersectPlanes_ParallelPlanes_ReturnsFalse()
		{
			var a = new Plane3(Vector3.UnitX, 0f);
			var b = new Plane3(Vector3.UnitX, 1f);
			var c = new Plane3(Vector3.UnitY, 0f);

			Assert.IsFalse(
				FrustumOperations.TryIntersectPlanes(in a, in b, in c, out _));
		}

		[Test]
		public void IntersectPlanes_AxisPlanes_ReturnsOrigin()
		{
			var a = new Plane3(Vector3.UnitX, 0f);
			var b = new Plane3(Vector3.UnitY, 0f);
			var c = new Plane3(Vector3.UnitZ, 0f);

			Assert.IsTrue(
				FrustumOperations.TryIntersectPlanes(in a, in b, in c, out Vector3 point));

			Assert.Less(point.Length(), 1e-5f);
		}

		#endregion

		#region Transform

		[Test]
		public void Transform_Translation_MovesFrustum()
		{
			var translation = Matrix4x4.CreateTranslation(10f, 0f, 0f);

			Assert.IsTrue(
				FrustumOperations.TryTransform(in _frustum, in translation, out Frustum3 moved));

			// A point inside the original frustum, shifted by the same
			// translation, is inside the moved frustum.
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in moved, new Vector3(10f, 0f, -5f)));

			// The unshifted point is now outside (camera moved away).
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in moved, new Vector3(0f, 0f, -5f)));
		}

		[Test]
		public void Transform_Rotation_RotatesPlanes()
		{
			// 90 degrees around Y: view forward (0,0,-1) becomes (-1,0,0).
			var rotation = Matrix4x4.CreateRotationY(MathF.PI / 2f);

			Assert.IsTrue(
				FrustumOperations.TryTransform(in _frustum, in rotation, out Frustum3 rotated));

			Vector3 expectedNearNormal = Vector3.TransformNormal(
				new Vector3(0f, 0f, -1f),
				rotation);

			Assert.Less(
				Vector3.Distance(rotated.Near.Normal, expectedNearNormal),
				1e-2f,
				$"near normal {rotated.Near.Normal} != {expectedNearNormal}");

			// A point along the new view direction at depth 5 is inside.
			Vector3 alongView = expectedNearNormal * 5f;

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in rotated, alongView));
		}

		[Test]
		public void Transform_MatchesReextractedEquivalentMatrix()
		{
			var rotation = Matrix4x4.CreateFromAxisAngle(
				Vector3.UnitY,
				MathF.PI / 6f);

			var translation = Matrix4x4.CreateTranslation(3f, -2f, 7f);

			Matrix4x4 transform = rotation * translation;

			Assert.IsTrue(
				FrustumOperations.TryTransform(in _frustum, in transform, out Frustum3 transformed));

			// Reference: re-extract from inverse(transform) * vp.
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveVP(90f, 1f, NEAR, FAR);

			Matrix4x4.Invert(transform, out Matrix4x4 inverse);

			Matrix4x4 referenceVP = inverse * vp;

			Frustum3 reference = Frustum3Ops.ExtractFromViewProjection(
				in referenceVP,
				EClipSpaceConvention.Direct3D);

			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				FrustumTestHelpers.AssertPlaneEquals(
					reference[(EFrustumPlane)i],
					transformed[(EFrustumPlane)i],
					2e-2f,
					$"plane {(EFrustumPlane)i}");
			}
		}

		[Test]
		public void Transform_NonInvertible_ReturnsFalseAndSafeFrustum()
		{
			// Zero scale on Y: singular.
			var singular = Matrix4x4.CreateScale(1f, 0f, 1f);

			Assert.IsFalse(
				FrustumOperations.TryTransform(in _frustum, in singular, out Frustum3 result));

			// Safe fallback: classifies everything inside.
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in result, new Vector3(1e5f, 0f, 0f)));
		}

		#endregion

		#region Intersection and union

		[Test]
		public void Intersect_SameFrustum_ContainsOriginalCorners()
		{
			Frustum3 intersection = FrustumOperations.Intersect(
				in _frustum,
				in _frustum);

			var corners = new Vector3[Frustum3.CornerCount];
			FrustumOperations.TryGetCorners(in _frustum, corners);

			foreach (Vector3 corner in corners)
			{
				Assert.AreNotEqual(
					EFrustumClassification.Outside,
					FrustumQueries.ClassifyPoint(in intersection, corner),
					$"corner {corner} lost by self-intersection");
			}
		}

		[Test]
		public void Intersect_OverlappingFrusta_ContainsOverlapRegion()
		{
			// Second frustum: same orientation, translated +2 in x. The
			// overlap region's center-ish point must survive.
			var view = FrustumTestHelpers.View(
				new Vector3(2f, 0f, 0f),
				Quaternion.Identity);

			Matrix4x4 vp = view * FrustumTestHelpers.PerspectiveVP(90f, 1f, NEAR, FAR);

			Frustum3 other = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			Frustum3 intersection = FrustumOperations.Intersect(
				in _frustum,
				in other);

			// Point in the overlap: between the two camera positions, at
			// depth 5 for both (world z = -5, x = 1).
			Vector3 overlapPoint = new Vector3(1f, 0f, -5f);

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in _frustum, overlapPoint),
				"probe inside first frustum");

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in other, overlapPoint),
				"probe inside second frustum");

			Assert.AreNotEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in intersection, overlapPoint),
				"overlap point lost by intersection");
		}

		[Test]
		public void Intersect_DisjointFrusta_ReturnsDegenerateSafeResult()
		{
			// Second frustum far to the right, facing away: disjoint.
			var view = FrustumTestHelpers.View(
				new Vector3(1000f, 0f, 0f),
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI));

			Matrix4x4 vp = view * FrustumTestHelpers.PerspectiveVP(60f, 1f, NEAR, FAR);

			Frustum3 other = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			Frustum3 intersection = FrustumOperations.Intersect(
				in _frustum,
				in other);

			// Original frustum's center-depth point is NOT inside the
			// degenerate intersection.
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in intersection, new Vector3(0f, 0f, -5f)));
		}

		[Test]
		public void Union_ContainsBothFrusta()
		{
			var rng = new System.Random(999);

			for (int i = 0; i < 20; i++)
			{
				Frustum3 a = FrustumTestHelpers.RandomFrustum(rng);
				Frustum3 b = FrustumTestHelpers.RandomFrustum(rng);

				Frustum3 union = FrustumOperations.UnionApproximate(in a, in b);

				var cornersA = new Vector3[Frustum3.CornerCount];
				var cornersB = new Vector3[Frustum3.CornerCount];

				if (!FrustumOperations.TryGetCorners(in a, cornersA)
					|| !FrustumOperations.TryGetCorners(in b, cornersB))
				{
					continue;
				}

				foreach (Vector3 corner in cornersA)
				{
					Assert.AreNotEqual(
						EFrustumClassification.Outside,
						FrustumQueries.ClassifyPoint(in union, corner),
						$"iteration {i}: union lost corner of a: {corner}");
				}

				foreach (Vector3 corner in cornersB)
				{
					Assert.AreNotEqual(
						EFrustumClassification.Outside,
						FrustumQueries.ClassifyPoint(in union, corner),
						$"iteration {i}: union lost corner of b: {corner}");
				}
			}
		}

		[Test]
		public void Union_WithItself_EqualsItself()
		{
			Frustum3 union = FrustumOperations.UnionApproximate(
				in _frustum,
				in _frustum);

			// The union inflates by a documented 1e-3 relative epsilon to
			// absorb float32 corner noise, so distances may differ by
			// roughly 1% of the plane offset.
			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				FrustumTestHelpers.AssertPlaneEquals(
					_frustum[(EFrustumPlane)i],
					union[(EFrustumPlane)i],
					5e-2f,
					$"plane {(EFrustumPlane)i}");
			}
		}

		#endregion

		#region Depth split

		[Test]
		public void SplitRatios_Linear_AreUniform()
		{
			float[] ratios = new float[5];

			FrustumOperations.GetSplitRatios(4, EDepthSplitScheme.Linear, 0.5f, ratios);

			Assert.AreEqual(0f, ratios[0]);
			Assert.AreEqual(0.25f, ratios[1], 1e-6f);
			Assert.AreEqual(0.5f, ratios[2], 1e-6f);
			Assert.AreEqual(0.75f, ratios[3], 1e-6f);
			Assert.AreEqual(1f, ratios[4]);
		}

		[Test]
		public void SplitRatios_Logarithmic_MonotonicAndDenseNearCamera()
		{
			float[] ratios = new float[5];

			FrustumOperations.GetSplitRatios(4, EDepthSplitScheme.Logarithmic, 0f, ratios);

			for (int i = 1; i < ratios.Length; i++)
			{
				Assert.Greater(ratios[i], ratios[i - 1], "monotonic");
			}

			Assert.AreEqual(0f, ratios[0]);
			Assert.AreEqual(1f, ratios[4]);

			// Dense near the camera: first slice narrower than the linear
			// 0.25, last slice wider.
			Assert.Less(ratios[1], 0.25f, "first slice narrower than linear");
			Assert.Greater(1f - ratios[3], 0.25f, "last slice wider than linear");
		}

		[Test]
		public void SplitRatios_Blended_LiesBetweenLinearAndLog()
		{
			float[] linear = new float[5];
			float[] log = new float[5];
			float[] blended = new float[5];

			FrustumOperations.GetSplitRatios(4, EDepthSplitScheme.Linear, 0f, linear);
			FrustumOperations.GetSplitRatios(4, EDepthSplitScheme.Logarithmic, 0f, log);
			FrustumOperations.GetSplitRatios(4, EDepthSplitScheme.Blended, 0.5f, blended);

			for (int i = 1; i < 4; i++)
			{
				float min = MathF.Min(linear[i], log[i]);
				float max = MathF.Max(linear[i], log[i]);

				Assert.GreaterOrEqual(blended[i], min - 1e-6f, $"ratio {i} below range");
				Assert.LessOrEqual(blended[i], max + 1e-6f, $"ratio {i} above range");
			}
		}

		[Test]
		public void Split_ChildrenTileParent()
		{
			var children = new Frustum3[4];

			Assert.IsTrue(
				FrustumOperations.TrySplitByDepth(
					in _frustum,
					EDepthSplitScheme.Linear,
					0.5f,
					4,
					children));

			// Child i far plane == child i+1 near plane (flipped).
			// Interior cuts overlap by a small conservative slack; assert
			// co-planarity (normals anti-parallel, boundary positions
			// within slack of each other).
			float depth = _frustum.Near.SignedDistanceTo(
				GetCorners(in _frustum)[4]);

			for (int i = 0; i < 3; i++)
			{
				Plane3 childFar = children[i].Far;
				Plane3 nextNear = children[i + 1].Near;

				Assert.Less(
					Vector3.Distance(nextNear.Normal, -childFar.Normal),
					1e-4f,
					$"boundary {i}: normals anti-parallel");

				// Interior cuts coincide (consecutive children share the
				// boundary plane); float32 corner extraction noise keeps
				// them within a few millimeters.
				float boundaryGap = MathF.Abs(
					childFar.Flipped().Distance - nextNear.Distance);

				Assert.Less(boundaryGap, 5e-2f, $"boundary {i}: coincident cut planes");
			}

			// First child's near == parent's near; last child's far ==
			// parent's far.
			FrustumTestHelpers.AssertPlaneEquals(
				_frustum.Near, children[0].Near, 1e-4f, "first near");

			FrustumTestHelpers.AssertPlaneEquals(
				_frustum.Far, children[3].Far, 1e-4f, "last far");

			// Side planes are inherited unchanged.
			FrustumTestHelpers.AssertPlaneEquals(
				_frustum.Left, children[1].Left, 1e-6f, "side plane inherited");
		}

		[Test]
		public void Split_ChildrenCoverParentVolume()
		{
			var rng = new System.Random(31337);

			Frustum3 parent = FrustumTestHelpers.RandomFrustum(rng);

			var parentCorners = new Vector3[Frustum3.CornerCount];

			Assert.IsTrue(
				FrustumOperations.TryGetCorners(in parent, parentCorners));

			var children = new Frustum3[5];

			Assert.IsTrue(
				FrustumOperations.TrySplitByDepth(
					in parent,
					EDepthSplitScheme.Logarithmic,
					0f,
					5,
					children));

			// Sample along the four side edges at random ratios, pulled
			// slightly toward the frustum axis (interpolating toward the
			// edge's midpoints — NOT scaling toward the world origin, which
			// would move the point OFF the edge for rotated/off-origin
			// frusta); every sample must be inside at least one child.
			for (int i = 0; i < 300; i++)
			{
				int edge = rng.Next(4);

				float ratio = (float)rng.NextDouble();

				Vector3 onEdge = Vector3.Lerp(
					parentCorners[edge],
					parentCorners[edge + 4],
					ratio);

				// Pull toward the frustum CENTROID, not toward the edge
				// midpoint: a side edge is the intersection line of two side
				// planes, so any point along it (including its midpoint)
				// sits exactly ON those planes. The centroid is genuinely
				// interior; a 5% pull keeps the sample clear of the side
				// planes' float noise while still exercising the near/far
				// tiling at that ratio.
				Vector3 centroid = Vector3.Zero;

				for (int c = 0; c < Frustum3.CornerCount; c++)
				{
					centroid += parentCorners[c];
				}

				centroid /= Frustum3.CornerCount;

				Vector3 sample = Vector3.Lerp(onEdge, centroid, 0.05f);

				bool covered = false;

				foreach (Frustum3 child in children)
				{
					if (FrustumQueries.ClassifyPoint(in child, sample)
						!= EFrustumClassification.Outside)
					{
						covered = true;
						break;
					}
				}

				Assert.IsTrue(covered, $"sample at ratio {ratio} on edge {edge} not covered");
			}

			// All parent corners covered. Corners sit exactly ON planes, so
			// coverage here uses a classification tolerance proportional to
			// the frustum extent (plane-distance noise from corner
			// reconstruction is ~1e-5 of the diagonal at these scales);
			// the strict sample sweep above is the hole-finding part.
			float cornerTolerance = (parentCorners[4] - parentCorners[0]).Length()
				* 1e-4f;

			foreach (Vector3 corner in parentCorners)
			{
				bool covered = false;

				foreach (Frustum3 child in children)
				{
					if (FrustumQueries.ClassifyPoint(in child, corner)
							!= EFrustumClassification.Outside
						|| IsWithinTolerance(in child, corner, cornerTolerance))
					{
						covered = true;
						break;
					}
				}

				Assert.IsTrue(covered, $"parent corner {corner} not covered");
			}
		}

		/// <summary>
		/// True when the point's signed distance to every child plane is at
		/// worst <paramref name="tolerance"/> negative (on-or-slightly-outside
		/// counts as covered).
		/// </summary>
		private static bool IsWithinTolerance(
			in Frustum3 child,
			Vector3 point,
			float tolerance)
		{
			return child.Left.SignedDistanceTo(point) >= -tolerance
				&& child.Right.SignedDistanceTo(point) >= -tolerance
				&& child.Bottom.SignedDistanceTo(point) >= -tolerance
				&& child.Top.SignedDistanceTo(point) >= -tolerance
				&& child.Near.SignedDistanceTo(point) >= -tolerance
				&& child.Far.SignedDistanceTo(point) >= -tolerance;
		}

		[Test]
		public void Split_ChildrenAreStrictSubRangesOfParentDepth()
		{
			var children = new Frustum3[4];

			Assert.IsTrue(
				FrustumOperations.TrySplitByDepth(
					in _frustum,
					EDepthSplitScheme.Linear,
					0.5f,
					4,
					children));

			// Each child fits inside the parent: parent corners that lie in
			// the child's depth range classify as inside the child, and a
			// point midway in slice i is NOT inside slice i+2.
			for (int i = 0; i < 2; i++)
			{
				float midRatio = (i + 0.5f) / 4f;

				var parentCorners = new Vector3[Frustum3.CornerCount];
				FrustumOperations.TryGetCorners(in _frustum, parentCorners);

				Vector3 sample = Vector3.Lerp(
					parentCorners[0],
					parentCorners[4],
					midRatio);

				sample = new Vector3(sample.X * 0.5f, sample.Y * 0.5f, sample.Z);

				Assert.AreEqual(
					EFrustumClassification.Inside,
					FrustumQueries.ClassifyPoint(in children[i], sample),
					$"slice {i} contains its midpoint");

				Assert.AreEqual(
					EFrustumClassification.Outside,
					FrustumQueries.ClassifyPoint(in children[i + 2], sample),
					$"slice {i + 2} excludes slice {i} midpoint");
			}
		}

		[Test]
		public void Split_SingleSplit_EqualsParent()
		{
			var children = new Frustum3[1];

			Assert.IsTrue(
				FrustumOperations.TrySplitByDepth(
					in _frustum,
					EDepthSplitScheme.Linear,
					0.5f,
					1,
					children));

			FrustumTestHelpers.AssertPlaneEquals(
				_frustum.Near, children[0].Near, 1e-4f, "near");

			FrustumTestHelpers.AssertPlaneEquals(
				_frustum.Far, children[0].Far, 1e-4f, "far");
		}

		#endregion

		#region Oblique near-plane clipping

		[Test]
		public void ObliqueProjection_D3D_ExtractedNearPlaneEqualsClipPlane()
		{
			Matrix4x4 view = Matrix4x4.Identity;

			Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(
				MathF.PI / 2f, 1f, NEAR, FAR);

			// Keep y >= -0.5 (clip below).
			Plane3 clip = Plane3.FromPointNormal(
				new Vector3(0f, -0.5f, 0f),
				Vector3.UnitY);

			Assert.IsTrue(
				FrustumOperations.TryCalculateObliqueProjection(
					in view,
					in projection,
					in clip,
					EClipSpaceConvention.Direct3D,
					out Matrix4x4 oblique));

			Matrix4x4 vp = view * oblique;

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			FrustumTestHelpers.AssertPlaneEquals(
				clip,
				f.Near,
				1e-2f,
				"oblique near plane == clip plane");
		}

		[Test]
		public void ObliqueProjection_D3D_KeepsPositiveSide_ClipsNegativeSide()
		{
			Matrix4x4 view = Matrix4x4.Identity;

			Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(
				MathF.PI / 2f, 1f, NEAR, FAR);

			Plane3 clip = Plane3.FromPointNormal(
				new Vector3(0f, -0.5f, 0f),
				Vector3.UnitY);

			FrustumOperations.TryCalculateObliqueProjection(
				in view,
				in projection,
				in clip,
				EClipSpaceConvention.Direct3D,
				out Matrix4x4 oblique);

			Matrix4x4 vp = view * oblique;

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			// Just behind the clip plane (kept side), center of view.
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(0f, -0.4f, -1f)));

			// Below the clip plane: clipped.
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(0f, -5f, -5f)));
		}

		[Test]
		public void ObliqueProjection_OpenGL_ExtractedNearPlaneEqualsClipPlane()
		{
			Matrix4x4 view = Matrix4x4.Identity;

			Matrix4x4 projection = FrustumTestHelpers.PerspectiveGL(
				90f, 1f, NEAR, FAR);

			Plane3 clip = Plane3.FromPointNormal(
				new Vector3(0f, -0.5f, 0f),
				Vector3.UnitY);

			Assert.IsTrue(
				FrustumOperations.TryCalculateObliqueProjection(
					in view,
					in projection,
					in clip,
					EClipSpaceConvention.OpenGL,
					out Matrix4x4 oblique));

			Matrix4x4 vp = view * oblique;

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.OpenGL);

			FrustumTestHelpers.AssertPlaneEquals(
				clip,
				f.Near,
				1e-2f,
				"oblique GL near plane == clip plane");

			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(0f, -5f, -5f)));
		}

		[Test]
		public void ObliqueProjection_ReversedZ_Throws()
		{
			Matrix4x4 view = Matrix4x4.Identity;

			Matrix4x4 projection = FrustumTestHelpers.PerspectiveReversedZ(
				90f, 1f, NEAR, FAR);

			Plane3 clip = Plane3.FromPointNormal(Vector3.Zero, Vector3.UnitY);

			Assert.Throws<System.ArgumentException>(
				() => FrustumOperations.TryCalculateObliqueProjection(
					in view,
					in projection,
					in clip,
					EClipSpaceConvention.Direct3DReversedZ,
					out _));
		}

		[Test]
		public void WithObliqueNearPlane_ReplacesNearPlane()
		{
			Plane3 clip = Plane3.FromPointNormal(
				new Vector3(0f, -0.5f, 0f),
				Vector3.UnitY);

			Frustum3 clipped = FrustumOperations.WithObliqueNearPlane(
				in _frustum,
				in clip);

			FrustumTestHelpers.AssertPlaneEquals(
				clip.Normalized(),
				clipped.Near,
				1e-5f,
				"near plane replaced");

			// Other planes untouched.
			FrustumTestHelpers.AssertPlaneEquals(
				_frustum.Far, clipped.Far, 1e-6f, "far untouched");

			// Classification follows the new near plane.
			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in clipped, new Vector3(0f, -5f, -5f)));
		}

		#endregion

		#region Bounding AABB

		[Test]
		public void BoundingAABB_ContainsAllCorners()
		{
			Assert.IsTrue(
				FrustumOperations.TryGetBoundingAABB(in _frustum, out SpacePartitioning.AABB3 bounds));

			var corners = new Vector3[Frustum3.CornerCount];

			FrustumOperations.TryGetCorners(in _frustum, corners);

			foreach (Vector3 corner in corners)
			{
				Assert.IsTrue(bounds.Contains(corner), $"corner {corner} outside bounds");
			}
		}

		#endregion
	}
}
