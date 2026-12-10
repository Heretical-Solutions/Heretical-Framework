using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// <see cref="GlobalPosition"/> value semantics, arithmetic and explicit
	/// conversions.
	/// </summary>
	[TestFixture]
	public class GlobalPositionTests
	{
		[Test]
		public void Zero_HasZeroComponents()
		{
			Assert.AreEqual(Vector3.Zero, GlobalPosition.Zero.Value);
		}

		[Test]
		public void Components_MatchConstructorArguments()
		{
			var p = new GlobalPosition(1f, -2f, 3.5f);

			Assert.AreEqual(1f, p.X);
			Assert.AreEqual(-2f, p.Y);
			Assert.AreEqual(3.5f, p.Z);
		}

		[Test]
		public void Add_VectorDelta_Translates()
		{
			var a = new GlobalPosition(10f, 0f, -5f);

			GlobalPosition result = a + new Vector3(1f, 2f, 3f);

			Assert.AreEqual(new Vector3(11f, 2f, -2f), result.Value);
		}

		[Test]
		public void Add_VectorDelta_OnLeft_Translates()
		{
			var a = new GlobalPosition(10f, 0f, -5f);

			GlobalPosition result = new Vector3(1f, 2f, 3f) + a;

			Assert.AreEqual(new Vector3(11f, 2f, -2f), result.Value);
		}

		[Test]
		public void Subtract_VectorDelta_TranslatesBack()
		{
			var a = new GlobalPosition(10f, 0f, -5f);

			GlobalPosition result = a - new Vector3(1f, 2f, 3f);

			Assert.AreEqual(new Vector3(9f, -2f, -8f), result.Value);
		}

		[Test]
		public void Subtract_TwoPositions_ReturnsRawDifference()
		{
			var a = new GlobalPosition(100f, 50f, 25f);
			var b = new GlobalPosition(60f, 50f, 30f);

			Vector3 difference = a - b;

			Assert.AreEqual(new Vector3(40f, 0f, -5f), difference);
		}

		[Test]
		public void ExplicitConversions_RoundTrip()
		{
			var original = new Vector3(123.5f, -45.25f, 6f);

			var wrapped = (GlobalPosition)original;

			var unwrapped = (Vector3)wrapped;

			Assert.AreEqual(original, unwrapped);
		}

		[Test]
		public void Equality_SameComponents_AreEqual()
		{
			var a = new GlobalPosition(1f, 2f, 3f);
			var b = new GlobalPosition(1f, 2f, 3f);

			Assert.IsTrue(a == b);
			Assert.IsFalse(a != b);
			Assert.IsTrue(a.Equals(b));
			Assert.IsTrue(a.Equals((object)b));
			Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
		}

		[Test]
		public void Equality_DifferentComponents_AreNotEqual()
		{
			var a = new GlobalPosition(1f, 2f, 3f);
			var b = new GlobalPosition(1f, 2f, 4f);

			Assert.IsFalse(a == b);
			Assert.IsTrue(a != b);
			Assert.IsFalse(a.Equals(null));
		}
	}
}
