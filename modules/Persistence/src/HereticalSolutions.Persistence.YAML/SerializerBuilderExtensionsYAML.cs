using HereticalSolutions.Persistence.YAML.Factories;

namespace HereticalSolutions.Persistence.YAML
{
	/// <summary>
	/// Builder extensions for the YAML format.
	/// </summary>
	public static class SerializerBuilderExtensionsYAML
	{
		/// <summary>Uses the YAML format for the command being built.</summary>
		public static ISerializationCommandBuilder ToYAML(
			this ISerializationCommandBuilder builder,
			YAMLPersistenceFactory yamlPersistenceFactory)
		{
			return builder.ToFormat(
				() => yamlPersistenceFactory.BuildYAMLSerializer());
		}
	}
}
