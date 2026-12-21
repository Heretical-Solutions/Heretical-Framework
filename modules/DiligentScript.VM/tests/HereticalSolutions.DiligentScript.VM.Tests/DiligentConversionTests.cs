using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	[TestFixture]
	public class DiligentConversionTests
	{
		private DiligentTypeConversions conversions;

		[SetUp]
		public void Setup()
		{
			conversions = new DiligentTypeConversions();
		}

		[Test]
		public void Numeric_promotion_widens_to_wider_kind()
		{
			var a = DiligentValue.FromInt(2);
			var b = DiligentValue.FromFloat(1.5);

			Assert.IsTrue(conversions.TryPromoteNumeric(ref a, ref b));
			Assert.AreEqual(EDiligentValueKind.Float, a.Kind);
			Assert.AreEqual(2.0, a.Real);

			a = DiligentValue.FromInt(2);
			b = DiligentValue.FromLong(3);

			Assert.IsTrue(conversions.TryPromoteNumeric(ref a, ref b));
			Assert.AreEqual(EDiligentValueKind.Long, a.Kind);
		}

		[Test]
		public void Promotion_rejects_non_numeric()
		{
			var a = DiligentValue.FromInt(2);
			var b = DiligentValue.FromString("x");

			Assert.IsFalse(conversions.TryPromoteNumeric(ref a, ref b));
		}

		[Test]
		public void Widening_is_lossless()
		{
			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromInt(7), EDiligentValueKind.Long, out var l));
			Assert.AreEqual(7L, l.Numeric);

			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromLong(7), EDiligentValueKind.Float, out var f));
			Assert.AreEqual(7.0, f.Real);
		}

		[Test]
		public void Narrowing_is_checked()
		{
			// Non-integral float → int must fail (no silent truncation).
			Assert.IsFalse(conversions.TryConvert(
				DiligentValue.FromFloat(2.5), EDiligentValueKind.Int, out _));

			// Overflow long → int must fail.
			Assert.IsFalse(conversions.TryConvert(
				DiligentValue.FromLong(int.MaxValue + 1L), EDiligentValueKind.Int, out _));

			// Exact values pass.
			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromFloat(2.0), EDiligentValueKind.Int, out var i));
			Assert.AreEqual(2, i.Numeric);
		}

		[Test]
		public void String_conversions_are_invariant()
		{
			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromString("42"), EDiligentValueKind.Int, out var i));
			Assert.AreEqual(42, i.Numeric);

			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromString("1.5"), EDiligentValueKind.Float, out var f));
			Assert.AreEqual(1.5, f.Real);

			Assert.IsFalse(conversions.TryConvert(
				DiligentValue.FromString("not a number"), EDiligentValueKind.Int, out _));

			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromInt(42), EDiligentValueKind.String, out var s));
			Assert.AreEqual("42", s.Ref);
		}

		[Test]
		public void Bool_conversions_are_strict()
		{
			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromBool(true), EDiligentValueKind.Int, out var i));
			Assert.AreEqual(1, i.Numeric);

			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromInt(1), EDiligentValueKind.Bool, out var b));
			Assert.AreEqual(1, b.Numeric);

			// Only 0/1 convert — no truthiness.
			Assert.IsFalse(conversions.TryConvert(
				DiligentValue.FromInt(5), EDiligentValueKind.Bool, out _));

			Assert.IsTrue(conversions.TryConvert(
				DiligentValue.FromString("true"), EDiligentValueKind.Bool, out b));
			Assert.AreEqual(1, b.Numeric);
		}
	}
}
