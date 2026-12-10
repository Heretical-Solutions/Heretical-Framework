#if XML_SUPPORT

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.XML.Factories
{
	/// <summary>
	/// Factory for the XML format serializer.
	/// </summary>
	public class XMLPersistenceFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public XMLPersistenceFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds the XML format serializer.</summary>
		public XMLSerializer BuildXMLSerializer()
		{
			return new XMLSerializer(
				loggerResolver?.GetLogger<XMLSerializer>());
		}
	}
}

#endif
