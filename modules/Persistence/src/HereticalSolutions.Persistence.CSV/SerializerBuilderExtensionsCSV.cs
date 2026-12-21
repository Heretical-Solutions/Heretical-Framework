using HereticalSolutions.Persistence.CSV.Factories;

namespace HereticalSolutions.Persistence.CSV
{
	/// <summary>
	/// Builder extensions for the CSV format.
	/// </summary>
	public static class SerializerBuilderExtensionsCSV
	{
		/// <summary>Uses the CSV format for the command being built.</summary>
		public static ISerializationCommandBuilder ToCSV(
			this ISerializationCommandBuilder builder,
			CSVPersistenceFactory csvPersistenceFactory,
			bool includeHeader = true)
		{
			return builder.ToFormat(
				() => csvPersistenceFactory.BuildCSVSerializer(includeHeader));
		}
	}
}
