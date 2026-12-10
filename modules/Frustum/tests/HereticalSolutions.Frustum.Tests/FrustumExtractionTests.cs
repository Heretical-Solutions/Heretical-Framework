using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Frustum.Tests
{
	/// <summary>
	/// Gribb-Hartmann extraction tests against hand-computed plane
	/// equations of known matrices, plus degenerate-input guards.
	/// </summary>
	/// <remarks>
	/// All known matrices use the System.Numerics view convention: the
	/// camera looks down local -Z, so the inward near-plane normal of an
	/// identity-view frustum is (0, 0, -1) with distance -near.
	/// </remarks>
	[TestFixture]
	public class FrustumExtractionTests
	{
		// Perspective: 60 degrees vertical fov, aspect 1.5, near 1,
		// far 100, identity view.
		// tanY = tan(30°) = 0.5774, tanX = 0.8660.
		// Near:  z = -1   -> normal (0,0,-1),  d = -1
		// Far:   z = -100 -> normal (0,0,1),   d = 100
		// Left:  through origin, normal (cos, 0, -sin),
		//        len = sqrt(1 + tanX²) = 1.3229
		//        -> (0.7559, 0, -0.6547), d = 0
		// Bottom: (0, 0.8660, -0.5), d = 0

		[Test]
		public void Extract_PerspectiveD3D_NearFarPlanesMatchHandComputed()
		{
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveVP(60f, 1.5f, 1f, 100f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, -1f), -1f),
				f.Near,
				FrustumTestHelpers.TOLERANCE,
				"near plane");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, 1f), 100f),
				f.Far,
				FrustumTestHelpers.TOLERANCE,
				"far plane");
		}

		[Test]
		public void Extract_PerspectiveD3D_SidePlanesMatchHandComputed()
		{
			float aspect = 1.5f;
			float tanY = MathF.Tan(30f * MathF.PI / 180f);
			float tanX = tanY * aspect;

			float lenX = MathF.Sqrt(1f + tanX * tanX);
			float lenY = MathF.Sqrt(1f + tanY * tanY);

			Matrix4x4 vp = FrustumTestHelpers.PerspectiveVP(60f, aspect, 1f, 100f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(1f / lenX, 0f, -tanX / lenX), 0f),
				f.Left,
				FrustumTestHelpers.TOLERANCE,
				"left plane");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(-1f / lenX, 0f, -tanX / lenX), 0f),
				f.Right,
				FrustumTestHelpers.TOLERANCE,
				"right plane");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 1f / lenY, -tanY / lenY), 0f),
				f.Bottom,
				FrustumTestHelpers.TOLERANCE,
				"bottom plane");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, -1f / lenY, -tanY / lenY), 0f),
				f.Top,
				FrustumTestHelpers.TOLERANCE,
				"top plane");
		}

		[Test]
		public void Extract_TranslatedView_NearPlaneFollowsCamera()
		{
			// Camera at (10, 0, 0) looking down -Z: the near plane z = -1
			// shifts with the camera in x but stays at view depth 1.
			Matrix4x4 view = Matrix4x4.CreateTranslation(-10f, 0f, 0f);

			Matrix4x4 vp = view * FrustumTestHelpers.PerspectiveVP(60f, 1.5f, 1f, 100f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, -1f), -1f),
				f.Near,
				FrustumTestHelpers.TOLERANCE,
				"near plane");

			// A point at world (10, 0, -5) is inside; (0, 0, -5) is behind
			// the camera's left frustum edge... camera-relative it is at
			// x = -10: far outside.
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(10f, 0f, -5f)));

			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(-10f, 0f, -5f)));
		}

		[Test]
		public void Extract_OrthographicD3D_AllPlanesAxisAligned()
		{
			// Width 4 (x in [-2, 2]), height 2 (y in [-1, 1]),
			// near 0.5, far 50, identity view.
			Matrix4x4 vp = FrustumTestHelpers.OrthographicVP(4f, 2f, 0.5f, 50f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(1f, 0f, 0f), 2f), f.Left,
				FrustumTestHelpers.TOLERANCE, "left");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(-1f, 0f, 0f), 2f), f.Right,
				FrustumTestHelpers.TOLERANCE, "right");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 1f, 0f), 1f), f.Bottom,
				FrustumTestHelpers.TOLERANCE, "bottom");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, -1f, 0f), 1f), f.Top,
				FrustumTestHelpers.TOLERANCE, "top");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, -1f), -0.5f), f.Near,
				FrustumTestHelpers.TOLERANCE, "near");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, 1f), 50f), f.Far,
				FrustumTestHelpers.TOLERANCE, "far");
		}

		[Test]
		public void Extract_PerspectiveOpenGL_NearFarMatchHandComputed()
		{
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveGL(60f, 1.5f, 1f, 100f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.OpenGL);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, -1f), -1f), f.Near,
				FrustumTestHelpers.TOLERANCE, "near");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, 1f), 100f), f.Far,
				FrustumTestHelpers.TOLERANCE, "far");

			float tanX = MathF.Tan(30f * MathF.PI / 180f) * 1.5f;
			float lenX = MathF.Sqrt(1f + tanX * tanX);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(1f / lenX, 0f, -tanX / lenX), 0f), f.Left,
				FrustumTestHelpers.TOLERANCE, "left");
		}

		[Test]
		public void Extract_PerspectiveReversedZ_NearFarSwappedCorrectly()
		{
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveReversedZ(60f, 1.5f, 1f, 100f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3DReversedZ);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, -1f), -1f), f.Near,
				FrustumTestHelpers.TOLERANCE, "near");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, 1f), 100f), f.Far,
				FrustumTestHelpers.TOLERANCE, "far");
		}

		[Test]
		public void Extract_OrthographicOpenGL_NearFarMatchHandComputed()
		{
			// OpenGL ortho: x in [-2, 2], y in [-1, 1], z in [near=-0.5
			// mapped to -w, far=-50 mapped to +w].
			// z' = -2/(f-n) * z - (f+n)/(f-n), w' = 1.
			float near = 0.5f;
			float far = 50f;

			var gl = new Matrix4x4(
				0.5f, 0f, 0f, 0f,
				0f, 1f, 0f, 0f,
				0f, 0f, -2f / (far - near), 0f,
				0f, 0f, -(far + near) / (far - near), 1f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in gl,
				EClipSpaceConvention.OpenGL);

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, -1f), -near), f.Near,
				FrustumTestHelpers.TOLERANCE, "near");

			FrustumTestHelpers.AssertPlaneEquals(
				new Plane3(new Vector3(0f, 0f, 1f), far), f.Far,
				FrustumTestHelpers.TOLERANCE, "far");
		}

		[Test]
		public void Extract_NaNMatrix_YieldsEverythingInside_AndTryReturnsFalse()
		{
			Matrix4x4 nan = new Matrix4x4(
				float.NaN, 0f, 0f, 0f,
				0f, 1f, 0f, 0f,
				0f, 0f, 1f, 0f,
				0f, 0f, 0f, 1f);

			bool clean = Frustum3Ops.TryExtractFromViewProjection(
				in nan,
				EClipSpaceConvention.Direct3D,
				out Frustum3 f);

			Assert.IsFalse(clean);

			// Safe classification: nothing is ever reported outside.
			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(1e6f, -1e6f, 0f)));
		}

		[Test]
		public void Extract_ZeroMatrix_YieldsEverythingInside()
		{
			Matrix4x4 zero = new Matrix4x4(
				0f, 0f, 0f, 0f,
				0f, 0f, 0f, 0f,
				0f, 0f, 0f, 0f,
				0f, 0f, 0f, 0f);

			Frustum3 f = Frustum3Ops.ExtractFromViewProjection(
				in zero,
				EClipSpaceConvention.Direct3D);

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(42f, -17f, 999f)));
		}

		[Test]
		public void Extract_ValidMatrix_TryReturnsTrue_AndPlanesNormalized()
		{
			Matrix4x4 vp = FrustumTestHelpers.PerspectiveVP(90f, 1f, 0.5f, 200f);

			bool clean = Frustum3Ops.TryExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D,
				out Frustum3 f);

			Assert.IsTrue(clean);

			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				float length = f[(EFrustumPlane)i].Normal.Length();

				Assert.AreEqual(1f, length, 1e-4f, $"plane {(EFrustumPlane)i} normalized");
			}
		}

		[Test]
		public void Extract_InfiniteComponent_YieldsEverythingInside()
		{
			Matrix4x4 inf = new Matrix4x4(
				1f, 0f, 0f, 0f,
				0f, float.PositiveInfinity, 0f, 0f,
				0f, 0f, 1f, 0f,
				0f, 0f, 0f, 1f);

			bool clean = Frustum3Ops.TryExtractFromViewProjection(
				in inf,
				EClipSpaceConvention.Direct3D,
				out Frustum3 f);

			Assert.IsFalse(clean);

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in f, Vector3.Zero));
		}
	}
}
