using System.Numerics;

using Unity.Mathematics;

using NUnit.Framework;

namespace HereticalSolutions.Math.Unity.Tests
{
	[TestFixture]
	public sealed class MathematicsConversionsTests
	{
		[Test]
		public void Vector2_ToMathematics_CopiesComponents()
		{
			var result = new Vector2(1.5f, -2.25f).ToMathematics();

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
		}

		[Test]
		public void Vector3_ToMathematics_CopiesComponents()
		{
			var result = new Vector3(1.5f, -2.25f, 3.75f).ToMathematics();

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
			Assert.AreEqual(3.75f, result.z);
		}

		[Test]
		public void Vector4_ToMathematics_CopiesComponents()
		{
			var result = new Vector4(1.5f, -2.25f, 3.75f, -4.125f).ToMathematics();

			Assert.AreEqual(1.5f, result.x);
			Assert.AreEqual(-2.25f, result.y);
			Assert.AreEqual(3.75f, result.z);
			Assert.AreEqual(-4.125f, result.w);
		}

		[Test]
		public void Quaternion_ToMathematics_CopiesComponents_WithoutNormalization()
		{
			var result = new Quaternion(0.1f, 0.2f, 0.3f, 0.9f).ToMathematics();

			Assert.AreEqual(0.1f, result.value.x);
			Assert.AreEqual(0.2f, result.value.y);
			Assert.AreEqual(0.3f, result.value.z);
			Assert.AreEqual(0.9f, result.value.w);
		}

		[Test]
		public void Float2_ToNumericsAndBack_RoundTripsExactly()
		{
			var mathematics = new float2(1.5f, -2.25f);

			var numerics = mathematics.ToNumerics();
			Assert.AreEqual(1.5f, numerics.X);
			Assert.AreEqual(-2.25f, numerics.Y);

			var roundTrip = numerics.ToMathematics();
			Assert.AreEqual(1.5f, roundTrip.x);
			Assert.AreEqual(-2.25f, roundTrip.y);
		}

		[Test]
		public void Float3_ToNumericsAndBack_RoundTripsExactly()
		{
			var mathematics = new float3(1.5f, -2.25f, 3.75f);

			var numerics = mathematics.ToNumerics();
			Assert.AreEqual(1.5f, numerics.X);
			Assert.AreEqual(-2.25f, numerics.Y);
			Assert.AreEqual(3.75f, numerics.Z);

			var roundTrip = numerics.ToMathematics();
			Assert.AreEqual(1.5f, roundTrip.x);
			Assert.AreEqual(-2.25f, roundTrip.y);
			Assert.AreEqual(3.75f, roundTrip.z);
		}

		[Test]
		public void Float4_ToNumericsAndBack_RoundTripsExactly()
		{
			var mathematics = new float4(1.5f, -2.25f, 3.75f, -4.125f);

			var numerics = mathematics.ToNumerics();
			Assert.AreEqual(1.5f, numerics.X);
			Assert.AreEqual(-2.25f, numerics.Y);
			Assert.AreEqual(3.75f, numerics.Z);
			Assert.AreEqual(-4.125f, numerics.W);

			var roundTrip = numerics.ToMathematics();
			Assert.AreEqual(1.5f, roundTrip.x);
			Assert.AreEqual(-2.25f, roundTrip.y);
			Assert.AreEqual(3.75f, roundTrip.z);
			Assert.AreEqual(-4.125f, roundTrip.w);
		}

		[Test]
		public void Quaternion_ToNumerics_ExposesTheComponentsAsVector4()
		{
			// Pins the source API shape: ToNumerics(quaternion) returns a Vector4 (x, y, z, w);
			// the quaternion-shaped conversion is the separate ToNumericsQuaternion below.
			var result = new quaternion(0.1f, 0.2f, 0.3f, 0.9f).ToNumerics();

			Assert.AreEqual(0.1f, result.X);
			Assert.AreEqual(0.2f, result.Y);
			Assert.AreEqual(0.3f, result.Z);
			Assert.AreEqual(0.9f, result.W);
		}

		[Test]
		public void Quaternion_ToNumericsQuaternion_RoundTripsExactly()
		{
			var mathematics = new quaternion(0.1f, 0.2f, 0.3f, 0.9f);

			var numerics = mathematics.ToNumericsQuaternion();
			Assert.AreEqual(0.1f, numerics.X);
			Assert.AreEqual(0.2f, numerics.Y);
			Assert.AreEqual(0.3f, numerics.Z);
			Assert.AreEqual(0.9f, numerics.W);

			var roundTrip = numerics.ToMathematics();
			Assert.AreEqual(0.1f, roundTrip.value.x);
			Assert.AreEqual(0.2f, roundTrip.value.y);
			Assert.AreEqual(0.3f, roundTrip.value.z);
			Assert.AreEqual(0.9f, roundTrip.value.w);
		}

		[Test]
		public void Quaternion_Identity_RoundTripsExactly()
		{
			var numerics = quaternion.identity.ToNumericsQuaternion();

			Assert.AreEqual(0f, numerics.X);
			Assert.AreEqual(0f, numerics.Y);
			Assert.AreEqual(0f, numerics.Z);
			Assert.AreEqual(1f, numerics.W);

			var roundTrip = numerics.ToMathematics();
			Assert.AreEqual(0f, roundTrip.value.x);
			Assert.AreEqual(0f, roundTrip.value.y);
			Assert.AreEqual(0f, roundTrip.value.z);
			Assert.AreEqual(1f, roundTrip.value.w);
		}
	}
}
