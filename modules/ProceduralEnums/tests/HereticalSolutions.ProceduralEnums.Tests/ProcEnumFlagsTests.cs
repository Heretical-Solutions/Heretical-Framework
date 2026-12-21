using NUnit.Framework;

using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Tests
{
	[TestFixture]
	public class ProcEnumFlagsTests
	{
		private IProcEnumRegistry<string, ETestString> registry;

		private ETestString a;
		private ETestString b;
		private ETestString c;

		[SetUp]
		public void SetUp()
		{
			registry = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[]
					{
						("A", 0),
						("B", 0),
						("C", 0),
					});

			a = registry["A"];
			b = registry["B"];
			c = registry["C"];
		}

		#region Composition

		[Test]
		public void S1_Union_ContainsBothMembers()
		{
			var set = registry.None.With(a) | registry.None.With(b);

			Assert.IsTrue(set.Has(a));
			Assert.IsTrue(set.Has(b));
			Assert.IsFalse(set.Has(c));
		}

		[Test]
		public void S2_Intersection_KeepsSharedMembers()
		{
			var ab = registry.None.With(a).With(b);

			var result = ab & registry.None.With(a);

			Assert.AreEqual(registry.None.With(a), result);
		}

		[Test]
		public void S3_Xor_RemovesSharedMembers()
		{
			var ab = registry.None.With(a).With(b);

			var result = ab ^ registry.None.With(a);

			Assert.AreEqual(registry.None.With(b), result);
		}

		[Test]
		public void S4_Complement_HasEveryOtherMember_NoHighBits()
		{
			var complement = ~registry.None.With(a);

			Assert.IsFalse(complement.Has(a));
			Assert.IsTrue(complement.Has(b));
			Assert.IsTrue(complement.Has(c));

			// No bits beyond Count: complement of All is empty.
			Assert.AreEqual(0, (~registry.All).Count);
			Assert.IsTrue((~registry.All).IsEmpty);
		}

		[Test]
		public void S5_Has_OnCombinedSet_DoesNotThrow()
		{
			var combined = registry.None.With(a) | registry.None.With(b);

			Assert.DoesNotThrow(() => combined.Has(a));
			Assert.DoesNotThrow(() => combined.Has(c));
		}

		[Test]
		public void S9_With_Without_ValueSemantics()
		{
			var original = registry.None.With(a);

			var withB = original.With(b);
			var withoutA = original.Without(a);

			// Original unchanged (value semantics).
			Assert.IsTrue(original.Has(a));
			Assert.IsFalse(original.Has(b));

			Assert.IsTrue(withB.Has(b));
			Assert.IsFalse(withoutA.Has(a));
		}

		[Test]
		public void S10_Count_And_IsEmpty()
		{
			Assert.IsTrue(registry.None.IsEmpty);
			Assert.AreEqual(0, registry.None.Count);

			var set = registry.None.With(a).With(b);

			Assert.IsFalse(set.IsEmpty);
			Assert.AreEqual(2, set.Count);
		}

		[Test]
		public void S11_Members_EnumeratesInAscendingIndexOrder()
		{
			var set = registry.None.With(c).With(a); // indices 2 and 0

			var indices = new System.Collections.Generic.List<int>();

			foreach (var member in set.Members)
			{
				indices.Add(member.Index);
			}

			Assert.AreEqual(
				new[] { 0, 2 },
				indices.ToArray());
		}

		[Test]
		public void S14_All_HasExactlyCountBits_NoHighBits()
		{
			var all = registry.All;

			Assert.AreEqual(registry.Count, all.Count);

			foreach (var member in registry.Members)
			{
				Assert.IsTrue(all.Has(member));
			}
		}

		#endregion

		#region Equality

		[Test]
		public void S6_Equality_IdenticalMasks_Equal()
		{
			var left = registry.None.With(a).With(b);
			var right = registry.None.With(a).With(b);

			Assert.IsTrue(left == right);
			Assert.IsFalse(left != right);
			Assert.IsTrue(left.Equals(right));
		}

		[Test]
		public void S6_Equality_DifferentMasks_NotEqual()
		{
			var left = registry.None.With(a);
			var right = registry.None.With(b);

			Assert.IsFalse(left == right);
			Assert.IsTrue(left != right);
		}

		[Test]
		public void S7_DifferentRegistries_NeverEqual()
		{
			var other = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[] { ("A", 0), ("B", 0), ("C", 0) });

			// Same mask, different registry — must NOT be equal; a registry-blind comparison would wrongly equate them.
			var left = registry.None.With(a);
			var right = other.None.With(other["A"]);

			Assert.IsFalse(left == right);
			Assert.IsTrue(left != right);
		}

		[Test]
		public void S8_DefaultValue_Equality_NoThrow()
		{
			var defaultSet = default(ProcEnumFlags<string, ETestString>);
			var otherDefault = default(ProcEnumFlags<string, ETestString>);
			var initialized = registry.None;

			// default == default (both null registry, mask 0).
			Assert.IsTrue(defaultSet == otherDefault);

			// default != initialized-dregistry.
			Assert.IsFalse(defaultSet == initialized);

			Assert.DoesNotThrow(() => defaultSet.IsEmpty.ToString());
			Assert.DoesNotThrow(() => defaultSet.Count.ToString());
		}

		[Test]
		public void S12_GetHashCode_EqualForEqualSets()
		{
			var left = registry.None.With(a).With(b);
			var right = registry.None.With(a).With(b);

			Assert.AreEqual(
				left.GetHashCode(),
				right.GetHashCode());
		}

		[Test]
		public void S13_DefaultValue_OperationsThrow()
		{
			var defaultSet = default(ProcEnumFlags<string, ETestString>);

			Assert.IsTrue(defaultSet.IsEmpty);
			Assert.AreEqual(0, defaultSet.Count);

			Assert.Throws<System.InvalidOperationException>(
				() => defaultSet.Has(a));

			Assert.Throws<System.InvalidOperationException>(
				() => defaultSet.With(a));

			Assert.Throws<System.InvalidOperationException>(
				() => defaultSet.Without(a));

			Assert.Throws<System.InvalidOperationException>(
				() =>
				{
					var _ = defaultSet | registry.None;
				});

			Assert.Throws<System.InvalidOperationException>(
				() =>
				{
					var _ = ~defaultSet;
				});
		}

		#endregion

		#region Cross-registry rejection

		[Test]
		public void X1_Union_DifferentRegistries_Throws()
		{
			var other = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[] { ("A", 0) });

			Assert.Throws<System.ArgumentException>(
				() =>
				{
					var _ = registry.None | other.None;
				});
		}

		[Test]
		public void X2_Has_MemberFromOtherRegistry_Throws()
		{
			var other = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[] { ("A", 0) });

			Assert.Throws<System.ArgumentException>(
				() => registry.None.Has(other["A"]));
		}

		[Test]
		public void X3_With_MemberFromOtherRegistry_Throws()
		{
			var other = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[] { ("A", 0) });

			Assert.Throws<System.ArgumentException>(
				() => registry.None.With(other["A"]));
		}

		#endregion
	}
}
