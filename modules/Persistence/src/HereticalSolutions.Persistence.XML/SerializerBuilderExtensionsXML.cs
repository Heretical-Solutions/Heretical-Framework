#if XML_SUPPORT

using HereticalSolutions.Persistence.Builders;
using HereticalSolutions.Persistence.XML.Factories;

namespace HereticalSolutions.Persistence.XML
{
	/// <summary>
	/// Builder extensions for the XML format.
	/// </summary>
	public static class SerializerBuilderExtensionsXML
	{
		/// <summary>Uses the XML format for the command being built.</summary>
		public static ISerializationCommandBuilder ToXML(
			this ISerializationCommandBuilder builder,
			XMLPersistenceFactory xmlPersistenceFactory)
		{
			return builder.ToFormat(
				() => xmlPersistenceFactory.BuildXMLSerializer());
		}
	}
}

#endif
