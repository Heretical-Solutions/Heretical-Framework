using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Curves
{
	[TestFixture]
	public class CurveKeyOpsTests
	{
		private const float TOLERANCE = 1e-6f;

		[Test]
		public void AddKey_SortedInsert_ReturnsIndex()
		{
			var curve = new FloatCurveT();

			Assert.AreEqual(0, curve.AddKey(FloatKey.Auto(2f, 20f)));
			Assert.AreEqual(0, curve.AddKey(FloatKey.Auto(0f, 0f)));
			Assert.AreEqual(1, curve.AddKey(FloatKey.Auto(1f, 10f)));

			Assert.AreEqual(3, curve.KeyCount);
			Assert.AreEqual(0f, curve.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).Time, TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(2).Time, TOLERANCE);
			Assert.AreEqual(0f, curve.StartTime, TOLERANCE);
			Assert.AreEqual(2f, curve.EndTime, TOLERANCE);
		}

		[Test]
		public void AddKey_EqualTime_InsertsAfterExisting()
		{
			var curve = new FloatCurveT();

			int first = curve.AddKey(new FloatKey(1f, 5f, 0f, 0f, ETangentMode.Free));
			int second = curve.AddKey(new FloatKey(1f, 9f, 0f, 0f, ETangentMode.Free));

			Assert.AreEqual(0, first);
			Assert.AreEqual(1, second);
			Assert.AreEqual(5f, curve.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(9f, curve.GetKey(1).Value, TOLERANCE);
		}

		[Test]
		public void MoveKeyTime_Resorts_AndReturnsNewIndex()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 20f));

			// Move the t=0 key past the others.
			int newIndex = curve.MoveKeyTime(0, 1.5f);

			Assert.AreEqual(1, newIndex);
			Assert.AreEqual(1f, curve.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(1.5f, curve.GetKey(1).Time, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(2).Time, TOLERANCE);
		}

		[Test]
		public void RemoveKey_Removes_AndShiftsLaterIndices()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 20f));

			curve.RemoveKey(1);

			Assert.AreEqual(2, curve.KeyCount);
			Assert.AreEqual(0f, curve.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(1).Time, TOLERANCE);
		}

		[Test]
		public void SetKey_SameTime_ReplacesInPlace()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 20f));

			curve.SetKey(1, new FloatKey(1f, 42f, 0f, 0f, ETangentMode.Free));

			Assert.AreEqual(3, curve.KeyCount);
			Assert.AreEqual(1f, curve.GetKey(1).Time, TOLERANCE);
			Assert.AreEqual(42f, curve.GetKey(1).Value, TOLERANCE);
		}

		[Test]
		public void SetKey_DifferentTime_BehavesAsMoveKeyTime()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 20f));

			// Whole-key replace with a different time → re-sorts.
			curve.SetKey(0, new FloatKey(3f, 99f, 0f, 0f, ETangentMode.Free));

			Assert.AreEqual(3, curve.KeyCount);
			Assert.AreEqual(1f, curve.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(1).Time, TOLERANCE);
			Assert.AreEqual(3f, curve.GetKey(2).Time, TOLERANCE);
			Assert.AreEqual(99f, curve.GetKey(2).Value, TOLERANCE);
		}

		[Test]
		public void StructuralOps_InvalidateEarlierIndices()
		{
			// Documents the ICurve<TKey> index-invalidation contract: after a
			// structural op, re-acquire indices instead of reusing stale ones.
			var curve = new FloatCurveT();
			int k0 = curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));

			// Inserting before k0 shifts it; the stale index now addresses
			// a different key.
			curve.AddKey(FloatKey.Auto(-1f, -10f));

			Assert.AreEqual(3, curve.KeyCount);
			Assert.AreEqual(-1f, curve.GetKey(k0).Time, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(1).Time, TOLERANCE);
		}

		[Test]
		public void Wrap_DefaultsToClamp_AndIsSettable()
		{
			var curve = new FloatCurveT();

			Assert.AreEqual(ECurveWrap.Clamp, curve.Wrap);

			curve.Wrap = ECurveWrap.Loop;

			Assert.AreEqual(ECurveWrap.Loop, curve.Wrap);
		}
	}
}
