using NUnit.Framework;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// EntityRef behaviour (ER1–ER8): validity, equality, staleness semantics,
	/// None, hash consistency, string form.
	/// </summary>
	public class EntityRefTests
	{
		[Test]
		public void ER1_ValidRef_IsValid()
		{
			var r = new EntityRef(42, 7, 1);

			Assert.IsTrue(r.IsValid);
			Assert.AreEqual(42, r.Id);
			Assert.AreEqual(7, r.Generation);
			Assert.AreEqual(1, r.WorldId);
		}

		[Test]
		public void ER2_None_IsInvalid()
		{
			Assert.IsFalse(EntityRef.None.IsValid);
			Assert.AreEqual(-1, EntityRef.None.Id);
		}

		[Test]
		public void ER3_SameSlotSameGeneration_AreEqual()
		{
			var a = new EntityRef(42, 7, 0);
			var b = new EntityRef(42, 7, 0);

			Assert.IsTrue(a == b);
			Assert.IsTrue(a.Equals(b));
			Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
		}

		[Test]
		public void ER4_SameSlotDifferentGeneration_AreNotEqual()
		{
			// ABA guard: slot recycled, generation bumped -> stale ref must not match.
			var stale = new EntityRef(42, 7, 0);
			var current = new EntityRef(42, 8, 0);

			Assert.IsFalse(stale == current);
			Assert.IsTrue(stale != current);
		}

		[Test]
		public void ER5_DifferentWorld_AreNotEqual()
		{
			var a = new EntityRef(42, 7, 0);
			var b = new EntityRef(42, 7, 1);

			Assert.IsTrue(a != b);
		}

		[Test]
		public void ER6_DefaultWorldId_IsWorldAgnostic()
		{
			var r = new EntityRef(1, 0);

			Assert.AreEqual(-1, r.WorldId);
		}

		[Test]
		public void ER7_BoxedEquality_Works()
		{
			var a = new EntityRef(5, 1, 2);
			object boxed = new EntityRef(5, 1, 2);

			Assert.IsTrue(a.Equals(boxed));
			Assert.IsFalse(a.Equals("not a ref"));
			Assert.IsFalse(a.Equals(null));
		}

		[Test]
		public void ER8_ToString_IdentifiesValidAndNone()
		{
			Assert.AreEqual("Entity(None)", EntityRef.None.ToString());
			StringAssert.Contains("42", new EntityRef(42, 7, 0).ToString());
		}
	}
}
