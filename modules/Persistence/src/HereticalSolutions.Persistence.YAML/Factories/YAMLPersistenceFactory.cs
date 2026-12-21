using HereticalSolutions.Logging;

using YamlDotNet.Serialization;

namespace HereticalSolutions.Persistence.YAML.Factories
{
	/// <summary>
	/// Factory for the YAML format serializer. Builds matched
	/// serializer/deserializer pairs with the same settings both ways.
	/// </summary>
	public class YAMLPersistenceFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public YAMLPersistenceFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds the YAML format serializer.</summary>
		public YAMLSerializer BuildYAMLSerializer()
		{
			return new YAMLSerializer(
				new SerializerBuilder().Build(),
				new DeserializerBuilder().Build(),
				loggerResolver?.GetLogger<YAMLSerializer>());
		}
	}
}
