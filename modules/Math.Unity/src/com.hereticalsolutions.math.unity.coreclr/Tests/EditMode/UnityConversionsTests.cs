using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Math.Unity.Tests
{
	[TestFixture]
	public sealed class UnityConversionsTests
	{
		// Bounds round-trips involve float arithmetic ((center-extents)+(center+extents))*0.5
		// which can drift by an ULP between runtimes, so they are compared as doubles with an
		// explicit tolerance; every other conversion is an exact component copy.
		const double BoundsTolerance = 1e-5;

		[Test]
		public void Vector2_ToNumericsAndBack_RoundTripsExactly()
		{
			var numerics = new Vector2(1.5f, -2.25f);

			var engine = numerics.ToUnity();
			Assert.AreEqual(1.5f, engine.x);
			Assert.AreEqual(-2.25f, engine.y);

			var roundTrip = engine.ToNumerics();
			Assert.AreEqual(1.5f, roundTrip.X);
			Assert.AreEqual(-2.25f, roundTrip.Y);
		}

		[Test]
		public void Vector3_ToNumericsAndBack_RoundTripsExactly()
		{
			var numerics = new Vector3(1.5f, -2.25f, 3.75f);

			var engine = numerics.ToUnity();
			Assert.AreEqual(1.5f, engine.x);
			Assert.AreEqual(-2.25f, engine.y);
			Assert.AreEqual(3.75f, engine.z);

			var roundTrip = engine.ToNumerics();
			Assert.AreEqual(1.5f, roundTrip.X);
			Assert.AreEqual(-2.25f, roundTrip.Y);
			Assert.AreEqual(3.75f, roundTrip.Z);
		}

		[Test]
		public void Vector3_Zero_RoundTripsExactly()
		{
			var engine = Vector3.Zero.ToUnity();
			Assert.AreEqual(0f, engine.x);
			Assert.AreEqual(0f, engine.y);
			Assert.AreEqual(0f, engine.z);

			var roundTrip = engine.ToNumerics();
			Assert.AreEqual(0f, roundTrip.X);
			Assert.AreEqual(0f, roundTrip.Y);
			Assert.AreEqual(0f, roundTrip.Z);
		}

		[Test]
		public void Vector4_ToNumericsAndBack_RoundTripsExactly()
		{
			var numerics = new Vector4(1.5f, -2.25f, 3.75f, -4.125f);

			var engine = numerics.ToUnity();
			Assert.AreEqual(1.5f, engine.x);
			Assert.AreEqual(-2.25f, engine.y);
			Assert.AreEqual(3.75f, engine.z);
			Assert.AreEqual(-4.125f, engine.w);

			var roundTrip = engine.ToNumerics();
			Assert.AreEqual(1.5f, roundTrip.X);
			Assert.AreEqual(-2.25f, roundTrip.Y);
			Assert.AreEqual(3.75f, roundTrip.Z);
			Assert.AreEqual(-4.125f, roundTrip.W);
		}

		[Test]
		public void Quaternion_ToNumericsAndBack_RoundTripsExactly_WithoutNormalization()
		{
			var numerics = new Quaternion(0.1f, 0.2f, 0.3f, 0.9f);

			var engine = numerics.ToUnity();
			Assert.AreEqual(0.1f, engine.x);
			Assert.AreEqual(0.2f, engine.y);
			Assert.AreEqual(0.3f, engine.z);
			Assert.AreEqual(0.9f, engine.w);

			var roundTrip = engine.ToNumerics();
			Assert.AreEqual(0.1f, roundTrip.X);
			Assert.AreEqual(0.2f, roundTrip.Y);
			Assert.AreEqual(0.3f, roundTrip.Z);
			Assert.AreEqual(0.9f, roundTrip.W);
		}

		[Test]
		public void Matrix4x4_ToNumerics_TranslatesRowMajorToTheTransposedConvention()
		{
			// Unity stores translation in m03/m13/m23; System.Numerics in M41/M42/M43.
			var engine = new UnityEngine.Matrix4x4
			{
				m03 = 1f,
				m13 = 2f,
				m23 = 3f,
				m12 = 7f
			};

			var numerics = engine.ToNumerics();

			Assert.AreEqual(1f, numerics.M41);
			Assert.AreEqual(2f, numerics.M42);
			Assert.AreEqual(3f, numerics.M43);
			Assert.AreEqual(7f, numerics.M32);
			Assert.AreEqual(0f, numerics.M14);
			Assert.AreEqual(0f, numerics.M44);
		}

		[Test]
		public void Matrix4x4_ToUnity_InvertsTheTransposeBackToRowMajor()
		{
			var numerics = Matrix4x4.Identity;
			numerics.M41 = 1f;
			numerics.M42 = 2f;
			numerics.M43 = 3f;
			numerics.M32 = 7f;

			var engine = numerics.ToUnity();

			Assert.AreEqual(1f, engine.m03);
			Assert.AreEqual(2f, engine.m13);
			Assert.AreEqual(3f, engine.m23);
			Assert.AreEqual(7f, engine.m12);
			Assert.AreEqual(0f, engine.m30);
			// The identity diagonal survives the transpose: M11 → m00 and M44 → m33.
			Assert.AreEqual(1f, engine.m00);
			Assert.AreEqual(1f, engine.m33);
		}

		[Test]
		public void Matrix4x4_RoundTripsExactly_InBothDirections()
		{
			var engine = new UnityEngine.Matrix4x4
			{
				m00 = 1f, m01 = 2f, m02 = 3f, m03 = 4f,
				m10 = 5f, m11 = 6f, m12 = 7f, m13 = 8f,
				m20 = 9f, m21 = 10f, m22 = 11f, m23 = 12f,
				m30 = 13f, m31 = 14f, m32 = 15f, m33 = 16f
			};

			var roundTrip = engine.ToNumerics().ToUnity();

			Assert.AreEqual(1f, roundTrip.m00);
			Assert.AreEqual(2f, roundTrip.m01);
			Assert.AreEqual(3f, roundTrip.m02);
			Assert.AreEqual(4f, roundTrip.m03);
			Assert.AreEqual(5f, roundTrip.m10);
			Assert.AreEqual(6f, roundTrip.m11);
			Assert.AreEqual(7f, roundTrip.m12);
			Assert.AreEqual(8f, roundTrip.m13);
			Assert.AreEqual(9f, roundTrip.m20);
			Assert.AreEqual(10f, roundTrip.m21);
			Assert.AreEqual(11f, roundTrip.m22);
			Assert.AreEqual(12f, roundTrip.m23);
			Assert.AreEqual(13f, roundTrip.m30);
			Assert.AreEqual(14f, roundTrip.m31);
			Assert.AreEqual(15f, roundTrip.m32);
			Assert.AreEqual(16f, roundTrip.m33);
		}

		[Test]
		public void Bounds_ToNumerics_MapsCenterExtentsToMinMax()
		{
			// Binary-exact values: size (1, 2.5, 4) gives extents (0.5, 1.25, 2.0).
			var engine = new UnityEngine.Bounds(
				new UnityEngine.Vector3(1.5f, -2.25f, 3.75f),
				new UnityEngine.Vector3(1f, 2.5f, 4f));

			var bounds = engine.ToNumerics();

			Assert.AreEqual(1f, bounds.Min.X);
			Assert.AreEqual(-3.5f, bounds.Min.Y);
			Assert.AreEqual(1.75f, bounds.Min.Z);
			Assert.AreEqual(2f, bounds.Max.X);
			Assert.AreEqual(-1f, bounds.Max.Y);
			Assert.AreEqual(5.75f, bounds.Max.Z);
			Assert.AreEqual(1f, bounds.Size.X);
			Assert.AreEqual(2.5f, bounds.Size.Y);
			Assert.AreEqual(4f, bounds.Size.Z);
		}

		[Test]
		public void Bounds_RoundTrip_ToleratesFloat32Arithmetic()
		{
			// 0.1/0.2/0.3/0.7 are not binary-exact; the center/extents round trip can drift
			// by an ULP, so the comparison carries an explicit tolerance.
			var engine = new UnityEngine.Bounds(
				new UnityEngine.Vector3(0.1f, 0.2f, 0.3f),
				new UnityEngine.Vector3(0.7f, 0.6f, 0.5f));

			var roundTrip = engine.ToNumerics().ToUnity();

			Assert.AreEqual((double)engine.center.x, (double)roundTrip.center.x, BoundsTolerance);
			Assert.AreEqual((double)engine.center.y, (double)roundTrip.center.y, BoundsTolerance);
			Assert.AreEqual((double)engine.center.z, (double)roundTrip.center.z, BoundsTolerance);
			Assert.AreEqual((double)engine.size.x, (double)roundTrip.size.x, BoundsTolerance);
			Assert.AreEqual((double)engine.size.y, (double)roundTrip.size.y, BoundsTolerance);
			Assert.AreEqual((double)engine.size.z, (double)roundTrip.size.z, BoundsTolerance);
		}

		[Test]
		public void Bounds3_ToUnity_UsesCenterAndFullSize()
		{
			var bounds = Bounds3.FromMinMax(
				new Vector3(1f, -3.5f, 1.75f),
				new Vector3(2f, -1f, 5.75f));

			var engine = bounds.ToUnity();

			Assert.AreEqual(1.5f, engine.center.x);
			Assert.AreEqual(-2.25f, engine.center.y);
			Assert.AreEqual(3.75f, engine.center.z);
			Assert.AreEqual(1f, engine.size.x);
			Assert.AreEqual(2.5f, engine.size.y);
			Assert.AreEqual(4f, engine.size.z);
		}

		[Test]
		public void Color32_RoundTripsExactly_InBothDirections()
		{
			var engine = new UnityEngine.Color32(12, 234, 45, 99);

			var framework = engine.ToNumerics();
			Assert.AreEqual((byte)12, framework.R);
			Assert.AreEqual((byte)234, framework.G);
			Assert.AreEqual((byte)45, framework.B);
			Assert.AreEqual((byte)99, framework.A);

			var back = framework.ToUnity();
			Assert.AreEqual((byte)12, back.r);
			Assert.AreEqual((byte)234, back.g);
			Assert.AreEqual((byte)45, back.b);
			Assert.AreEqual((byte)99, back.a);
		}

		[Test]
		public void Color32_OpaqueDefault_RoundTripsWithAlpha255()
		{
			var engine = new UnityEngine.Color32(1, 2, 3, 255);
			Assert.AreEqual((byte)255, engine.a);

			var framework = engine.ToNumerics();
			Assert.AreEqual((byte)255, framework.A);

			var frameworkDefault = new Color32(4, 5, 6);
			Assert.AreEqual((byte)255, frameworkDefault.A);

			var back = frameworkDefault.ToUnity();
			Assert.AreEqual((byte)255, back.a);
		}
	}
}
