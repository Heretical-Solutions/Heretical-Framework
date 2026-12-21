using System;

namespace HereticalSolutions.Persistence.CSV
{
	/// <summary>
	/// Marks a POCO member for embedded cell encoding: the member is
	/// serialized into its CSV cell by re-entering the serializer with a scoped
	/// child command using the given inner format (default "json").
	/// </summary>
	[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
	public class CsvCellFormatAttribute
		: Attribute
	{
		/// <summary>The inner format identifier ("json", "seqbinary-base64", …).</summary>
		public string InnerFormatId { get; }

		public CsvCellFormatAttribute(
			string innerFormatId = "json")
		{
			InnerFormatId = innerFormatId;
		}
	}
}
