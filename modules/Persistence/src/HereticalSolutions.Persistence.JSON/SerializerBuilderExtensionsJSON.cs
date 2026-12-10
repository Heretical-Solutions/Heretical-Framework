using HereticalSolutions.Persistence.JSON.Factories;

namespace HereticalSolutions.Persistence.JSON
{
	/// <summary>
	/// Builder extensions for the JSON format.
	/// </summary>
	public static class SerializerBuilderExtensionsJSON
	{
		/// <summary>Uses the JSON format for the command being built.</summary>
		public static ISerializationCommandBuilder ToJSON(
			this ISerializationCommandBuilder builder,
			JSONPersistenceFactory jsonPersistenceFactory)
		{
			return builder.ToFormat(
				() => jsonPersistenceFactory.BuildJSONSerializer());
		}
	}
}