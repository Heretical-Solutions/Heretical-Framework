namespace HereticalSolutions.FileTracking
{
	public class FileChangeEvent
	{
		public enum ChangeType
		{
			Created,
			Modified,
			Deleted,
			Moved,
		}

		public ChangeType Type { get; set; }

		public string FilePath { get; set; }

		public string OldFilePath { get; set; }

		public FileMetadata Metadata { get; set; }
	}
}
