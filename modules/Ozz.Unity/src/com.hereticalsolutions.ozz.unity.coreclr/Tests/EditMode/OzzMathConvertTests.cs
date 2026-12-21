using NUnit.Framework;
using UnityEngine;

using OzzC;
using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Unity.Tests
{
	/// <summary>
	/// EditMode tests for <see cref="OzzMathConvert"/>: the Unity &lt;-&gt; ozz
	/// value conversions. All inputs and outputs are POD structs or UnityEngine
	/// value types; no test calls a P/Invoke entry point, so the suite is
	/// hermetic and needs no native library. Execution requires the Unity
	/// editor (owner-gated; Unity MCP was unavailable at landing).
	/// </summary>
	public class OzzMathConvertTests
	{
		[Test]
		public void Vector3_RoundTrips_ThroughOzz()
		{
			var v = new Vector3(1.5f, -2.25f, 3f);
			var ozz = OzzMathConvert.Vector3ToOzz(v);
			Assert.AreEqual(1.5f, ozz.x);
			Assert.AreEqual(-2.25f, ozz.y);
			Assert.AreEqual(3f, ozz.z);
			Assert.AreEqual(v, OzzMathConvert.OzzToVector3(ozz));
		}

		[Test]
		public void Quaternion_RoundTrips_ThroughOzz()
		{
			var q = new Quaternion(0f, 0.7071068f, 0f, 0.7071068f); // 90° about Y
			var ozz = OzzMathConvert.QuaternionToOzz(q);
			Assert.AreEqual(0f, ozz.x, 1e-5f);
			Assert.AreEqual(0.7071068f, ozz.y, 1e-5f);
			Assert.AreEqual(0f, ozz.z, 1e-5f);
			Assert.AreEqual(0.7071068f, ozz.w, 1e-5f);
			var back = OzzMathConvert.OzzToQuaternion(ozz);
			Assert.AreEqual(q.x, back.x, 1e-5f);
			Assert.AreEqual(q.y, back.y, 1e-5f);
			Assert.AreEqual(q.z, back.z, 1e-5f);
			Assert.AreEqual(q.w, back.w, 1e-5f);
		}

		[Test]
		public void FromColumnMajor_IdentityMatrix_MapsColumnsDirectly()
		{
			// ozzc_Float4x4.cols is column-major; a Unity identity Matrix4x4's
			// cols[i] are the column vectors.
			var m = OzzMathConvert.FromColumnMajor(Matrix4x4.identity.cols);
			Assert.AreEqual(16, m.Length);
			Assert.AreEqual(1f, m[0]);
			Assert.AreEqual(0f, m[1]);
			Assert.AreEqual(0f, m[2]);
			Assert.AreEqual(0f, m[3]);
			Assert.AreEqual(0f, m[4]);
			Assert.AreEqual(1f, m[5]);
			Assert.AreEqual(0f, m[6]);
			Assert.AreEqual(0f, m[7]);
			Assert.AreEqual(0f, m[8]);
			Assert.AreEqual(0f, m[9]);
			Assert.AreEqual(1f, m[10]);
			Assert.AreEqual(0f, m[11]);
			Assert.AreEqual(0f, m[12]);
			Assert.AreEqual(0f, m[13]);
			Assert.AreEqual(0f, m[14]);
			Assert.AreEqual(1f, m[15]);
		}

		[Test]
		public void Matrix4x4_RoundTrips_ThroughColumnMajor()
		{
			var original = Matrix4x4.TRS(new Vector3(1f, 2f, 3f), Quaternion.identity, Vector3.one);
			var round = OzzMathConvert.FromColumnMajor(OzzMathConvert.ToMatrix4x4(original).cols);
			for (int i = 0; i < 4; i++)
			{
				for (int j = 0; j < 4; j++)
				{
					Assert.AreEqual(original.GetColumn(i)[j], round.GetColumn(i)[j], 1e-5f);
				}
			}
		}

		[Test]
		public void ToOzzTransform_MapsAllThreeComponents()
		{
			var t = OzzMathConvert.ToOzzTransform(
				new Vector3(7f, 8f, 9f),
				new Quaternion(0f, 0f, 0f, 1f),
				new Vector3(2f, 2f, 2f));
			Assert.AreEqual(7f, t.translation.x);
			Assert.AreEqual(8f, t.translation.y);
			Assert.AreEqual(9f, t.translation.z);
			Assert.AreEqual(0f, t.rotation.x);
			Assert.AreEqual(0f, t.rotation.y);
			Assert.AreEqual(0f, t.rotation.z);
			Assert.AreEqual(1f, t.rotation.w);
			Assert.AreEqual(2f, t.scale.z);
		}

		[Test]
		public void ToBlendLayer_CopiesWeightAndTransformsMatrix()
		{
			var model = Matrix4x4.TRS(Vector3.one, Quaternion.identity, Vector3.one);
			var layer = OzzMathConvert.ToBlendLayer(0.25f, model);
			Assert.AreEqual(0.25f, layer.weight);
			var back = OzzMathConvert.FromColumnMajor(layer.transform);
			Assert.AreEqual(model.m00, back.m00, 1e-5f);
			Assert.AreEqual(model.m31, back.m31, 1e-5f);
		}
	}
}