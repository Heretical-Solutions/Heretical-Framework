using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.JSON.Factories
{
	/// <summary>
	/// Factory for the JSON format serializer.
	/// </summary>
	public class JSONPersistenceFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public JSONPersistenceFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds the JSON format serializer.</summary>
		public JSONSerializer BuildJSONSerializer()
		{
			return new JSONSerializer(
				loggerResolver?.GetLogger<JSONSerializer>());
		}
	}
}
