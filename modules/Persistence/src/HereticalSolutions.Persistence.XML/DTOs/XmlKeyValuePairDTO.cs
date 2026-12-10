#if XML_SUPPORT

using System;
using System.Xml.Serialization;

namespace HereticalSolutions.Persistence.XML
{
	/// <summary>
	/// XML surrogate for <see cref="HereticalSolutions.Persistence.KeyValuePairDTO"/>.
	/// Keys/values are embedded (pre-serialized) strings — filled by the visitor
	/// via the embedding mechanism, not by the format.
	/// </summary>
	[Serializable]
	public class XmlKeyValuePairDTO
		: HereticalSolutions.Persistence.IEmbeddedKeyValuePair
	{
		/// <inheritdoc/>
		[XmlElement("Key")]
		public string Key { get; set; }

		/// <inheritdoc/>
		[XmlElement("Value")]
		public string Value { get; set; }
	}
}

#endif
