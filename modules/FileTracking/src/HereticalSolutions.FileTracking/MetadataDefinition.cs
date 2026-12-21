using System;
using System.Collections.Generic;

namespace HereticalSolutions.FileTracking
{
	public class MetadataDefinition
	{
		public bool TrackFileHash { get; set; } = true;

		public bool TrackModifiedDate { get; set; } = true;

		public bool TrackFileSize { get; set; } = false;

		public Dictionary<string, object> CustomFields { get; set; } = new Dictionary<string, object>();

		public Func<string, FileMetadata> MetadataFactory { get; set; }
	}
}
