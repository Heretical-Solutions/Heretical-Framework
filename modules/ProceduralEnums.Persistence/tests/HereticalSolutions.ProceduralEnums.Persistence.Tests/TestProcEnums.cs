using HereticalSolutions.ProceduralEnums;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// String-valued test enum member.
	/// </summary>
	public class EPerm
		: ProcEnum<string, EPerm>
	{
		public EPerm(
			int index,
			string value,
			IProcEnumRegistry<string, EPerm> registry)
			: base(
				index,
				value,
				registry)
		{
		}
	}

	/// <summary>
	/// Int-valued test enum member (exercises the non-string value path).
	/// </summary>
	public class ECode
		: ProcEnum<int, ECode>
	{
		public ECode(
			int index,
			int value,
			IProcEnumRegistry<int, ECode> registry)
			: base(
				index,
				value,
				registry)
		{
		}
	}
}
