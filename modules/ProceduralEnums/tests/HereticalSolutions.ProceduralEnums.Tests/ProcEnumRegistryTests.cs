using NUnit.Framework;

using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Tests
{
	[TestFixture]
	public class ProcEnumRegistryTests
	{
		private IProcEnumRegistry<string, ETestString> registry;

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
		}

		[Test]
		public void R1_Indexer_ByIndex_RoundTrips()
		{
			for (int i = 0; i < registry.Count; i++)
			{
				Assert.AreEqual(i, registry[i].Index);
			}
		}

		[Test]
		public void R1_Indexer_ByIndex_OutOfRange_Throws()
		{
			Assert.Throws<System.ArgumentOutOfRangeException>(
				() =>
				{
					var _ = registry[-1];
				});

			Assert.Throws<System.ArgumentOutOfRangeException>(
				() =>
				{
					var _ = registry[registry.Count];
				});
		}

		[Test]
		public void R2_Indexer_ByValue_RoundTrips()
		{
			Assert.AreEqual("A", registry["A"].Value);
			Assert.AreEqual("B", registry["B"].Value);
			Assert.AreEqual("C", registry["C"].Value);
		}

		[Test]
		public void R2_Indexer_ByValue_Absent_Throws()
		{
			Assert.Throws<System.Collections.Generic.KeyNotFoundException>(
				() =>
				{
					var _ = registry["MISSING"];
				});
		}

		[Test]
		public void R3_TryGetByIndex_HitAndMiss()
		{
			Assert.IsTrue(registry.TryGetByIndex(0, out var hit));
			Assert.AreEqual(0, hit.Index);

			Assert.IsFalse(registry.TryGetByIndex(99, out var miss));
			Assert.IsNull(miss);
		}

		[Test]
		public void R3_TryGetByValue_HitAndMiss()
		{
			Assert.IsTrue(registry.TryGetByValue("B", out var hit));
			Assert.AreEqual("B", hit.Value);

			Assert.IsFalse(registry.TryGetByValue("MISSING", out var miss));
			Assert.IsNull(miss);
		}

		[Test]
		public void R4_Members_CountAndOrder()
		{
			Assert.AreEqual(registry.Count, registry.Members.Count);

			for (int i = 0; i < registry.Members.Count; i++)
			{
				Assert.AreEqual(i, registry.Members[i].Index);
			}
		}

		[Test]
		public void R5_None_And_All()
		{
			Assert.IsTrue(registry.None.IsEmpty);
			Assert.AreEqual(0, registry.None.Count);

			Assert.AreEqual(registry.Count, registry.All.Count);

			foreach (var member in registry.Members)
			{
				Assert.IsTrue(registry.All.Has(member));
			}
		}

		[Test]
		public void R6_Members_AreSingletons()
		{
			Assert.AreSame(registry[0], registry["A"]);
			Assert.AreSame(registry[1], registry.Members[1]);
		}

		[Test]
		public void R7_Member_Properties()
		{
			var member = registry["B"];

			Assert.AreEqual(1, member.Index);
			Assert.AreEqual("B", member.Value);
			Assert.AreSame(registry, member.Registry);
		}
	}
}
