using NUnit.Framework;

using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Tests
{
	[TestFixture]
	public class ProcEnumGuardTests
	{
		[Test]
		public void G1_BuildFromAttributes_NonStringValue_Throws()
		{
			var factory = new ProcEnumFactory();

			Assert.Throws<System.NotSupportedException>(
				() => factory.BuildFromAttributes<TestProcEnumAttribute, int, ETestInt>());
		}

		[Test]
		public void G2_Build_NullMembers_Throws()
		{
			var factory = new ProcEnumFactory();

			Assert.Throws<System.ArgumentNullException>(
				() => factory.Build<string, ETestString>(null));
		}

		[Test]
		public void G3_ProcEnum_NullRegistry_Throws()
		{
			Assert.Throws<System.ArgumentNullException>(
				() =>
				{
					var _ = new ProcEnum<string, ETestString>(
						0,
						"A",
						null);
				});
		}

		[Test]
		public void G4_ProcEnumRegistry_NullArguments_Throws()
		{
			Assert.Throws<System.ArgumentNullException>(
				() =>
				{
					var _ = new ProcEnumRegistry<string, ETestString>(
						null,
						(index, value, registry) => null);
				});

			Assert.Throws<System.ArgumentNullException>(
				() =>
				{
					var _ = new ProcEnumRegistry<string, ETestString>(
						new string[0],
						null);
				});
		}

		[Test]
		public void G5_ProcEnum_ToString_ReturnsValue()
		{
			var registry = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[]
					{
						("A", 0),
					});

			Assert.AreEqual(
				"A",
				registry["A"].ToString());
		}
	}
}