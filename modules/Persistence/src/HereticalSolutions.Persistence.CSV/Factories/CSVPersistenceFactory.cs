using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.CSV.Factories
{
	/// <summary>
	/// Factory for the CSV format serializer.
	/// </summary>
	public class CSVPersistenceFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public CSVPersistenceFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds the CSV format serializer.</summary>
		public CSVSerializer BuildCSVSerializer(
			bool includeHeader = true)
		{
			return new CSVSerializer(
				includeHeader,
				loggerResolver?.GetLogger<CSVSerializer>());
		}
	}
}
