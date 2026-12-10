using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Factories;

using HereticalSolutions.Persistence.JSON;
using HereticalSolutions.Persistence.JSON.Factories;

using HereticalSolutions.Logging;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.TypeConversion.JSON.Factories
{
	/// <summary>
	/// Composes the JSON conversion stack: a <see cref="JSONifier"/> over a
	/// whole-object serializer configured with the JSON format and a cached
	/// string medium, and a <see cref="StringConverter"/> wired to that
	/// JSONifier for JSON text conversion of non-primitive types.
	/// </summary>
	public class JSONTypeConversionFactory
	{
		private readonly PersistenceFactory persistenceFactory;

		private readonly JSONPersistenceFactory jsonPersistenceFactory;

		private readonly ILoggerResolver loggerResolver;

		public JSONTypeConversionFactory(
			PersistenceFactory persistenceFactory,
			JSONPersistenceFactory jsonPersistenceFactory,
			ILoggerResolver loggerResolver = null)
		{
			this.persistenceFactory = persistenceFactory;

			this.jsonPersistenceFactory = jsonPersistenceFactory;

			this.loggerResolver = loggerResolver;
		}

		/// <summary>
		/// Builds a <see cref="JSONifier"/> over a serializer whose current
		/// command uses the JSON format and a cached string medium shared with
		/// the JSONifier.
		/// </summary>
		/// <returns>The composed JSONifier.</returns>
		public JSONifier BuildJSONifier()
		{
			var jsonSerializer = persistenceFactory.BuildSerializer();

			var cachedStringMedium = persistenceFactory.BuildCachedStringMedium();

			jsonSerializer
				.New()
				.ToJSON(
					jsonPersistenceFactory)
				.AsMedium(
					() => cachedStringMedium)
				.Build(
					jsonSerializer);

			return new JSONifier(
				jsonSerializer,
				cachedStringMedium);
		}

		/// <summary>
		/// Builds a <see cref="StringConverter"/> wired to a fresh
		/// <see cref="JSONifier"/>, so non-primitive types convert through JSON
		/// text while strings, byte arrays, and primitives convert natively.
		/// </summary>
		/// <returns>The composed string converter.</returns>
		public StringConverter BuildStringConverterWithJSONifier()
		{
			ILogger logger = loggerResolver?.GetLogger<StringConverter>();

			var jsonifier = BuildJSONifier();

			return new StringConverter(
				jsonifier,

				logger);
		}
	}
}