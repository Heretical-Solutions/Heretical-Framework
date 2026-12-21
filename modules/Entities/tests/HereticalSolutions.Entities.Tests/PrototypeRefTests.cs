using NUnit.Framework;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// PrototypeRef / StableStringHash behaviour (PR1–PR6): deterministic
	/// FNV-1a hashing, stability across constructions, None handling.
	/// </summary>
	public class PrototypeRefTests
	{
		[Test]
		public void PR1_HashIsDeterministic()
		{
			var a = new PrototypeRef("Enemy");
			var b = new PrototypeRef("Enemy");

			Assert.AreEqual(a.Hash, b.Hash);
			Assert.IsTrue(a == b);
		}

		[Test]
		public void PR2_Fnv1a_KnownVector()
		{
			// FNV-1a 32-bit of "a" = 0xE40C292C.
			Assert.AreEqual(unchecked((int)0xE40C292C), StableStringHash.Compute("a"));
		}

		[Test]
		public void PR3_DifferentIds_Differ()
		{
			var a = new PrototypeRef("Enemy");
			var b = new PrototypeRef("Player");

			Assert.IsTrue(a != b);
			Assert.AreNotEqual(a.Hash, b.Hash);
		}

		[Test]
		public void PR4_None_IsInvalidAndZeroHash()
		{
			Assert.IsFalse(PrototypeRef.None.IsValid);
			Assert.AreEqual(0, PrototypeRef.None.Hash);
		}

		[Test]
		public void PR5_HashCode_IsHash()
		{
			var a = new PrototypeRef("Weapon.Rifle");

			Assert.AreEqual(a.Hash, a.GetHashCode());
		}

		[Test]
		public void PR6_ToString_IdentifiesValidAndNone()
		{
			Assert.AreEqual("Prototype(None)", PrototypeRef.None.ToString());
			StringAssert.Contains("Enemy", new PrototypeRef("Enemy").ToString());
		}
	}
}
