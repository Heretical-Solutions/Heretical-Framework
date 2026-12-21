using HereticalSolutions.ProceduralEnums;

namespace HereticalSolutions.ProceduralEnums.Tests
{
	/// <summary>
	/// String-valued test enum member.
	/// </summary>
	public class ETestString
		: ProcEnum<string, ETestString>
	{
		public ETestString(
			int index,
			string value,
			IProcEnumRegistry<string, ETestString> registry)
			: base(
				index,
				value,
				registry)
		{
		}
	}

	/// <summary>
	/// Int-valued test enum member.
	/// </summary>
	public class ETestInt
		: ProcEnum<int, ETestInt>
	{
		public ETestInt(
			int index,
			int value,
			IProcEnumRegistry<int, ETestInt> registry)
			: base(
				index,
				value,
				registry)
		{
		}
	}

	/// <summary>
	/// Declaration attribute for the attribute-scan tests.
	/// </summary>
	public class TestProcEnumAttribute
		: AProcEnumAttribute
	{
		public TestProcEnumAttribute()
			: base()
		{
		}

		public TestProcEnumAttribute(
			int order)
			: base(
				order)
		{
		}
	}

	/// <summary>
	/// First declaration site for the attribute-scan tests.
	/// </summary>
	public static class AttrDeclarationsA
	{
		[TestProcEnum]
		private const string ALPHA_STRING = "ALPHA";

		[TestProcEnum]
		private const string BETA_STRING = "BETA";
	}

	/// <summary>
	/// Second declaration site — verifies members declared across multiple
	/// classes are all discovered.
	/// </summary>
	public static class AttrDeclarationsB
	{
		[TestProcEnum]
		private const string GAMMA_STRING = "GAMMA";
	}
}
