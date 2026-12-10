#if XML_SUPPORT

using System;
using System.Xml.Serialization;

namespace HereticalSolutions.Persistence.XML
{
	/// <summary>
	/// XML surrogate for <see cref="HereticalSolutions.Persistence.RepositoryDTO"/>.
	/// Keys/values are pre-serialized to string by the
	/// <b>visitor</b> via the embedding mechanism (scoped child command, JSON
	/// inner format) — the surrogate DTOs carry the already-serialized payloads;
	/// the format's surrogate map only declares the type pairing.
	/// </summary>
	[Serializable]
	[XmlRoot("Repository")]
	public class XmlRepositoryDTO
	{
		/// <summary>Portable key type name.</summary>
		[XmlElement("KeyType")]
		public string KeyTypeName;

		/// <summary>Portable value type name.</summary>
		[XmlElement("ValueType")]
		public string ValueTypeName;

		/// <summary>Entries with embedded (pre-serialized) keys/values.</summary>
		[XmlArray("Entries")]
		[XmlArrayItem("Entry")]
		public XmlKeyValuePairDTO[] Entries;
	}
}

#endif
