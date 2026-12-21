using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Curves
{
	[TestFixture]
	public class TangentModeTests
	{
		private const float TOLERANCE = 1e-5f;

		// Hand-computed fixture:
		//   key0: t=0, v=0
		//   key1: t=1, v=1
		//   key2: t=2, v=0
		//   key3: t=3, v=1
		// Slopes: (0→1)=1, (1→2)=−1, (2→3)=1, (0→2)=0, (1→3)=0.
		// Auto (Catmull-Rom): key1 = (v2−v0)/(t2−t0) = 0;
		//   key2 = (v3−v1)/(t3−t1) = 0.
		// Endpoints: one-sided linear (key0 out = 1, in = 0; key3 in = 1,
		// out = 0).

		private static FloatCurveT Fixture(ETangentMode mode)
		{
			var curve = new FloatCurveT();

			curve.AddKey(new FloatKey(0f, 0f, 7f, 7f, mode));
			curve.AddKey(new FloatKey(1f, 1f, 7f, 7f, mode));
			curve.AddKey(new FloatKey(2f, 0f, 7f, 7f, mode));
			curve.AddKey(new FloatKey(3f, 1f, 7f, 7f, mode));

			return curve;
		}

		[Test]
		public void Flat_ZerosAllTangents()
		{
			var curve = Fixture(ETangentMode.Flat);

			for (int i = 0; i < 4; i++)
			{
				Assert.AreEqual(0f, curve.GetKey(i).InTangent, TOLERANCE);
				Assert.AreEqual(0f, curve.GetKey(i).OutTangent, TOLERANCE);
			}
		}

		[Test]
		public void Linear_SetsSegmentSlopes_OneSidedAtEndpoints()
		{
			var curve = Fixture(ETangentMode.Linear);

			Assert.AreEqual(0f, curve.GetKey(0).InTangent, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(0).OutTangent, TOLERANCE);

			Assert.AreEqual(1f, curve.GetKey(1).InTangent, TOLERANCE);
			Assert.AreEqual(-1f, curve.GetKey(1).OutTangent, TOLERANCE);

			Assert.AreEqual(-1f, curve.GetKey(2).InTangent, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(2).OutTangent, TOLERANCE);

			Assert.AreEqual(1f, curve.GetKey(3).InTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(3).OutTangent, TOLERANCE);
		}

		[Test]
		public void Auto_CatmullRom_InteriorZero_OneSidedEndpoints()
		{
			var curve = Fixture(ETangentMode.Auto);

			Assert.AreEqual(0f, curve.GetKey(0).InTangent, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(0).OutTangent, TOLERANCE);

			Assert.AreEqual(0f, curve.GetKey(1).InTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(1).OutTangent, TOLERANCE);

			Assert.AreEqual(0f, curve.GetKey(2).InTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(2).OutTangent, TOLERANCE);

			Assert.AreEqual(1f, curve.GetKey(3).InTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(3).OutTangent, TOLERANCE);
		}

		[Test]
		public void Free_LeavesStoredTangentsUntouched()
		{
			var curve = Fixture(ETangentMode.Free);

			for (int i = 0; i < 4; i++)
			{
				Assert.AreEqual(7f, curve.GetKey(i).InTangent, TOLERANCE);
				Assert.AreEqual(7f, curve.GetKey(i).OutTangent, TOLERANCE);
			}
		}

		[Test]
		public void Auto_NonUniformTimes_UsesNeighborSlopes()
		{
			// t = 0, 1, 3, 4 with v = 0, 2, 0, 2.
			// key1: (v2 − v0)/(t2 − t0) = 0/3 = 0.
			// key2: (v3 − v1)/(t3 − t1) = 0/3 = 0.
			// key0 out: (v1 − v0)/(t1 − t0) = 2. key3 in: 2.
			var curve = new FloatCurveT();

			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 2f));
			curve.AddKey(FloatKey.Auto(3f, 0f));
			curve.AddKey(FloatKey.Auto(4f, 2f));

			Assert.AreEqual(2f, curve.GetKey(0).OutTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(1).InTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(1).OutTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(2).InTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(2).OutTangent, TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(3).InTangent, TOLERANCE);
		}

		[Test]
		public void StructuralOp_ResolvesNeighbors()
		{
			var curve = new FloatCurveT();

			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 1f));

			// Before: key1's in-tangent = slope(0→1) = 1.
			Assert.AreEqual(1f, curve.GetKey(1).InTangent, TOLERANCE);

			// Insert a new key between them; neighbors must re-solve.
			curve.AddKey(FloatKey.Auto(0.5f, 0.25f));

			// key1 (the 0.5 key) auto: (v2 − v0)/(t2 − t0) = 1/1 = 1.
			Assert.AreEqual(1f, curve.GetKey(1).InTangent, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).OutTangent, TOLERANCE);

			// key2 (former key1) auto: endpoint, one-sided: slope(0.5→1) = 1.5.
			Assert.AreEqual(1.5f, curve.GetKey(2).InTangent, TOLERANCE);
		}

		[Test]
		public void RemoveKey_ResolvesNeighbors()
		{
			var curve = new FloatCurveT();

			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 2f));
			curve.AddKey(FloatKey.Auto(2f, 0f));

			// key1 auto: (v2 − v0)/(t2 − t0) = 0.
			Assert.AreEqual(0f, curve.GetKey(1).InTangent, TOLERANCE);

			curve.RemoveKey(0);

			// Now key0 is (1, 2): one-sided out = slope(1→2) = −2.
			Assert.AreEqual(-2f, curve.GetKey(0).OutTangent, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(0).InTangent, TOLERANCE);
		}
	}
}
