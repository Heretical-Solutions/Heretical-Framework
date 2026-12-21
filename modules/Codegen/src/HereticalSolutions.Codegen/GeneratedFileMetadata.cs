using System;

using Newtonsoft.Json;

namespace HereticalSolutions.Codegen
{
	/// <summary>
	/// Metadata for a single generated file.
	/// </summary>
	[Serializable]
	public class GeneratedFileMetadata
	{
		[JsonProperty("templatePath")]
		public string TemplatePath { get; set; }

		[JsonProperty("templateHash")]
		public string TemplateHash { get; set; }

		[JsonProperty("generatedFilePath")]
		public string GeneratedFilePath { get; set; }

		[JsonProperty("generatedHash")]
		public string GeneratedHash { get; set; }

		[JsonProperty("variant")]
		public string Variant { get; set; }

		[JsonProperty("attributeIndex")]
		public int AttributeIndex { get; set; }
	}
}
