using System.Collections.Generic;

namespace HereticalSolutions.FileTracking
{
	public class FileTrackerSettings
	{
		public string[] TrackedExtensions { get; set; }

		public string MetadataExtension { get; set; } = ".gmeta";

		public MetadataDefinition MetadataDefinition { get; set; } = new MetadataDefinition();

		public bool AutoGenerateMetadata { get; set; } = true;

		public bool Recursive { get; set; } = true;

		public int DebounceDelay { get; set; } = 100;

		public string[] IgnorePatterns { get; set; } = new[]
		{
			"*.Helper.scriban",
			"*.g.*.cs",
		};

		public HashSet<string> ExplicitlyIgnoredFiles { get; set; } = new HashSet<string>();
	}
}
