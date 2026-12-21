using System;
using System.Collections.Generic;

namespace HereticalSolutions.FileTracking
{
	public interface IFileTracker
		: IDisposable
	{
		void StartWatching(
			string directory,
			FileTrackerSettings settings);

		void StopWatching();

		void ScanAndInitialize();

		bool HasFileChanged(string filePath);

		FileMetadata GetMetadata(string filePath);

		void UpdateMetadata(
			string filePath,
			Dictionary<string, object> customData = null);

		event Action<FileChangeEvent> OnFileCreated;

		event Action<FileChangeEvent> OnFileModified;

		event Action<FileChangeEvent> OnFileDeleted;

		event Action<FileChangeEvent> OnFileMoved;
	}
}
