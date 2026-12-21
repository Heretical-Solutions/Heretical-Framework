using NUnit.Framework;

namespace HereticalSolutions.DiligentScript.Tests
{
	[TestFixture]
	public class DiligentValueTests
	{
		[Test]
		public void Factories_assign_kinds_and_payloads()
		{
			Assert.AreEqual(EDiligentValueKind.Int, DiligentValue.FromInt(5).Kind);
			Assert.AreEqual(5L, DiligentValue.FromInt(5).Numeric);

			Assert.AreEqual(EDiligentValueKind.Long, DiligentValue.FromLong(5L).Kind);

			Assert.AreEqual(EDiligentValueKind.Float, DiligentValue.FromFloat(2.5).Kind);
			Assert.AreEqual(2.5, DiligentValue.FromFloat(2.5).Real);

			Assert.AreEqual(EDiligentValueKind.Bool, DiligentValue.FromBool(true).Kind);
			Assert.AreEqual(1L, DiligentValue.FromBool(true).Numeric);

			Assert.AreEqual(EDiligentValueKind.String, DiligentValue.FromString("x").Kind);
			Assert.AreEqual("x", DiligentValue.FromString("x").Ref);

			Assert.AreEqual(EDiligentValueKind.Null, DiligentValue.Null.Kind);
		}

		[Test]
		public void Equality_is_kind_aware()
		{
			Assert.AreEqual(DiligentValue.FromInt(3), DiligentValue.FromInt(3));
			Assert.AreNotEqual(DiligentValue.FromInt(3), DiligentValue.FromLong(3));
			Assert.AreEqual(DiligentValue.FromString("a"), DiligentValue.FromString("a"));
			Assert.AreNotEqual(DiligentValue.FromString("a"), DiligentValue.FromString("b"));
			Assert.AreEqual(DiligentValue.Null, DiligentValue.Null);
			Assert.AreEqual(DiligentValue.FromFloat(1.5), DiligentValue.FromFloat(1.5));
		}

		[Test]
		public void Numeric_helpers()
		{
			Assert.IsTrue(DiligentValue.FromInt(1).IsNumeric);
			Assert.IsTrue(DiligentValue.FromLong(1).IsNumeric);
			Assert.IsTrue(DiligentValue.FromFloat(1).IsNumeric);
			Assert.IsFalse(DiligentValue.FromString("1").IsNumeric);

			Assert.AreEqual(2.0, DiligentValue.FromInt(2).AsDouble);
			Assert.AreEqual(2.5, DiligentValue.FromFloat(2.5).AsDouble);
		}
	}
}
