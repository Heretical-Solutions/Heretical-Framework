using NUnit.Framework;

using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Tests
{
	[TestFixture]
	public class ProcEnumFactoryTests
	{
		private ProcEnumFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new ProcEnumFactory();
		}

		[Test]
		public void F1_AttributeScan_BuildsAllDeclaredMembers()
		{
			var registry =
				factory.BuildFromAttributes<TestProcEnumAttribute, string, ETestString>();

			Assert.IsNotNull(registry);

			Assert.IsTrue(registry.TryGetByValue("ALPHA", out _));
			Assert.IsTrue(registry.TryGetByValue("BETA", out _));
			Assert.IsTrue(registry.TryGetByValue("GAMMA", out _));
		}

		[Test]
		public void F2_AttributeScan_MultipleDeclarationSites_AllFound()
		{
			// ALPHA + BETA are declared in AttrDeclarationsA, GAMMA in
			// AttrDeclarationsB — all must appear in one registry.
			var registry =
				factory.BuildFromAttributes<TestProcEnumAttribute, string, ETestString>();

			Assert.GreaterOrEqual(registry.Count, 3);
			Assert.IsTrue(registry.TryGetByValue("ALPHA", out _));
			Assert.IsTrue(registry.TryGetByValue("BETA", out _));
			Assert.IsTrue(registry.TryGetByValue("GAMMA", out _));
		}

		[Test]
		public void F3_EmptyDeclaration_ReturnsValidEmptyRegistry()
		{
			var registry = factory.Build<string, ETestString>(
				new (string, int)[0]);

			Assert.IsNotNull(registry);
			Assert.AreEqual(0, registry.Count);
			Assert.AreEqual(0, registry.Members.Count);
			Assert.IsTrue(registry.None.IsEmpty);
			Assert.AreEqual(0, registry.All.Count);
		}

		[Test]
		public void F4_DuplicateValue_Throws()
		{
			var ex = Assert.Throws<System.ArgumentException>(
				() => factory.Build<string, ETestString>(
					new[]
					{
						("A", 0),
						("A", 0),
					}));

			StringAssert.Contains("A", ex.Message);
		}

		[Test]
		public void F5_DuplicateExplicitOrder_Throws()
		{
			Assert.Throws<System.ArgumentException>(
				() => factory.Build<string, ETestString>(
					new[]
					{
						("A", 1),
						("B", 1),
					}));
		}

		[Test]
		public void F6_OverCap_Throws()
		{
			var members = new (string, int)[ProcEnumFactory.MaxMembers + 1];

			for (int i = 0; i < members.Length; i++)
			{
				members[i] = ("V" + i, 0);
			}

			Assert.Throws<System.InvalidOperationException>(
				() => factory.Build<string, ETestString>(members));
		}

		[Test]
		public void F7_ExplicitOrder_ClaimsIndex_AutoFillsFree()
		{
			var registry = factory.Build<string, ETestString>(
				new[]
				{
					("auto_a", 0),
					("two", 2),
					("auto_b", 0),
				});

			Assert.AreEqual(2, registry["two"].Index);
			Assert.AreEqual(0, registry["auto_a"].Index);
			Assert.AreEqual(1, registry["auto_b"].Index);
		}

		[Test]
		public void F7_ExplicitOrder_OutOfRange_Throws()
		{
			Assert.Throws<System.ArgumentException>(
				() => factory.Build<string, ETestString>(
					new[]
					{
						("A", 5),
						("B", 0),
					}));
		}

		[Test]
		public void F8_InputArray_NotMutated()
		{
			var input = new[]
			{
				("two", 2),
				("zero", 0),
				("one", 1),
			};

			var snapshot = (System.Collections.Generic.List<(string, int)>)
				new System.Collections.Generic.List<(string, int)>(input);

			factory.Build<string, ETestString>(input);

			// The caller's array order must be preserved.
			for (int i = 0; i < input.Length; i++)
			{
				Assert.AreEqual(snapshot[i], input[i]);
			}
		}

		[Test]
		public void F9_TupleBuild_IntValues_EquivalentRegistry()
		{
			var registry = factory.Build<int, ETestInt>(
				new[]
				{
					(10, 0),
					(20, 0),
					(30, 0),
				});

			Assert.AreEqual(3, registry.Count);
			Assert.AreEqual(10, registry[0].Value);
			Assert.AreEqual(20, registry[1].Value);
			Assert.AreEqual(30, registry[2].Value);

			// TValue == int collides with the int index indexer, so use the
			// explicit value lookup.
			Assert.IsTrue(registry.TryGetByValue(20, out var byValue));
			Assert.AreEqual(20, byValue.Value);
			Assert.AreEqual(1, byValue.Index);
		}

		[Test]
		public void F10_Indices_AreContiguous()
		{
			var registry = factory.Build<string, ETestString>(
				new[]
				{
					("c", 2),
					("a", 0),
					("b", 1),
					("auto_a", 0),
					("auto_b", 0),
				});

			var seen = new bool[registry.Count];

			foreach (var member in registry.Members)
			{
				Assert.GreaterOrEqual(member.Index, 0);
				Assert.Less(member.Index, registry.Count);
				Assert.IsFalse(seen[member.Index], "duplicate index");

				seen[member.Index] = true;
			}

			foreach (var present in seen)
			{
				Assert.IsTrue(present, "gap in indices");
			}
		}
	}
}
