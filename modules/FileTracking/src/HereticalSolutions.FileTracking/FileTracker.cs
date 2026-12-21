using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.FileTracking
{
	public class FileTracker
		: IFileTracker
	{
		private FileSystemWatcher watcher;

		private FileTrackerSettings settings;

		private string watchDirectory;

		private readonly Dictionary<string, Timer> debounceTimers = new Dictionary<string, Timer>();

		private readonly Dictionary<string, FileMetadata> metadataCache = new Dictionary<string, FileMetadata>();

		private bool isDisposed;

		public event Action<FileChangeEvent> OnFileCreated;

		public event Action<FileChangeEvent> OnFileModified;

		public event Action<FileChangeEvent> OnFileDeleted;

		public event Action<FileChangeEvent> OnFileMoved;

		public void StartWatching(
			string directory,
			FileTrackerSettings settings)
		{
			if (!Directory.Exists(directory))
			{
				throw new DirectoryNotFoundException($"Directory not found: {directory}");
			}

			this.watchDirectory = directory;

			this.settings = settings ?? new FileTrackerSettings();

			watcher = new FileSystemWatcher
			{
				Path = directory,
				IncludeSubdirectories = settings.Recursive,
				NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
							   NotifyFilters.LastWrite | NotifyFilters.CreationTime,
			};

			watcher.Created += OnFileSystemCreated;

			watcher.Changed += OnFileSystemChanged;

			watcher.Deleted += OnFileSystemDeleted;

			watcher.Renamed += OnFileSystemRenamed;

			watcher.EnableRaisingEvents = true;
		}

		public void StopWatching()
		{
			if (watcher != null)
			{
				watcher.EnableRaisingEvents = false;

				watcher.Created -= OnFileSystemCreated;

				watcher.Changed -= OnFileSystemChanged;

				watcher.Deleted -= OnFileSystemDeleted;

				watcher.Renamed -= OnFileSystemRenamed;

				watcher.Dispose();

				watcher = null;
			}

			foreach (var timer in debounceTimers.Values)
			{
				timer?.Dispose();
			}

			debounceTimers.Clear();
		}

		public void ScanAndInitialize()
		{
			if (string.IsNullOrEmpty(watchDirectory)
				|| !Directory.Exists(watchDirectory))
			{
				return;
			}

			var searchOption = settings.Recursive
				? SearchOption.AllDirectories
				: SearchOption.TopDirectoryOnly;

			var allFiles = Directory.GetFiles(
				watchDirectory,
				"*.*",
				searchOption);

			foreach (var file in allFiles)
			{
				if (ShouldIgnoreFile(file))
				{
					continue;
				}

				if (ShouldTrackFile(file))
				{
					EnsureMetadataExists(file);
				}
			}
		}

		public bool HasFileChanged(string filePath)
		{
			var metadata = GetMetadata(filePath);

			if (metadata == null)
			{
				return true;
			}

			if (!File.Exists(filePath))
			{
				return true;
			}

			var currentHash = FileMetadata.ComputeFileHash(filePath);

			return currentHash != metadata.FileHash;
		}

		public FileMetadata GetMetadata(string filePath)
		{
			if (metadataCache.TryGetValue(
				filePath,
				out var cached))
			{
				return cached;
			}

			var metadataPath = GetMetadataPath(filePath);

			var metadata = FileMetadata.Load(metadataPath);

			if (metadata != null)
			{
				metadataCache[filePath] = metadata;
			}

			return metadata;
		}

		public void UpdateMetadata(
			string filePath,
			Dictionary<string, object> customData = null)
		{
			if (!File.Exists(filePath))
			{
				return;
			}

			var metadata = FileMetadata.CreateFromFile(
				filePath,
				settings.MetadataDefinition);

			if (customData != null)
			{
				foreach (var kvp in customData)
				{
					metadata.CustomData[kvp.Key] = kvp.Value;
				}
			}

			var metadataPath = GetMetadataPath(filePath);

			metadata.Save(metadataPath);

			metadataCache[filePath] = metadata;
		}

		private void OnFileSystemCreated(
			object sender,
			FileSystemEventArgs e)
		{
			if (ShouldIgnoreFile(e.FullPath)
				|| !ShouldTrackFile(e.FullPath))
			{
				return;
			}

			DebounceAction(
				e.FullPath,
				() =>
					{
				if (Directory.Exists(e.FullPath))
				{
					return;
				}

				if (settings.AutoGenerateMetadata)
				{
					EnsureMetadataExists(e.FullPath);
				}

				var metadata = GetMetadata(e.FullPath);

				OnFileCreated?.Invoke(new FileChangeEvent
				{
					Type = FileChangeEvent
						.ChangeType
						.Created,
					FilePath = e.FullPath,
					Metadata = metadata,
				});
			});
		}

		private void OnFileSystemChanged(
			object sender,
			FileSystemEventArgs e)
		{
			if (ShouldIgnoreFile(e.FullPath)
				|| !ShouldTrackFile(e.FullPath))
			{
				return;
			}

			DebounceAction(
				e.FullPath,
				() =>
					{
				if (Directory.Exists(e.FullPath))
				{
					return;
				}

				if (!File.Exists(e.FullPath))
				{
					return;
				}

				if (HasFileChanged(e.FullPath))
				{
					UpdateMetadata(e.FullPath);

					var metadata = GetMetadata(e.FullPath);

					OnFileModified?.Invoke(new FileChangeEvent
					{
						Type = FileChangeEvent
							.ChangeType
							.Modified,
						FilePath = e.FullPath,
						Metadata = metadata,
					});
				}
			});
		}

		private void OnFileSystemDeleted(
			object sender,
			FileSystemEventArgs e)
		{
			if (ShouldIgnoreFile(e.FullPath))
			{
				return;
			}

			DebounceAction(
				e.FullPath,
				() =>
					{
				var metadata = GetMetadata(e.FullPath);

				metadataCache.Remove(e.FullPath);

				var metadataPath = GetMetadataPath(e.FullPath);

				if (File.Exists(metadataPath))
				{
					try
					{
						File.Delete(metadataPath);
					}
					catch
					{
					}
				}

				OnFileDeleted?.Invoke(new FileChangeEvent
				{
					Type = FileChangeEvent
						.ChangeType
						.Deleted,
					FilePath = e.FullPath,
					Metadata = metadata,
				});
			});
		}

		private void OnFileSystemRenamed(
			object sender,
			RenamedEventArgs e)
		{
			if (ShouldIgnoreFile(e.FullPath))
			{
				return;
			}

			DebounceAction(
				e.FullPath,
				() =>
					{
				var oldMetadataPath = GetMetadataPath(e.OldFullPath);

				var newMetadataPath = GetMetadataPath(e.FullPath);

				if (File.Exists(oldMetadataPath))
				{
					try
					{
						File.Move(
							oldMetadataPath,
							newMetadataPath);
					}
					catch
					{
					}
				}

				metadataCache.Remove(e.OldFullPath);

				UpdateMetadata(e.FullPath);

				var metadata = GetMetadata(e.FullPath);

				OnFileMoved?.Invoke(new FileChangeEvent
				{
					Type = FileChangeEvent
						.ChangeType
						.Moved,
					FilePath = e.FullPath,
					OldFilePath = e.OldFullPath,
					Metadata = metadata,
				});
			});
		}

		private void DebounceAction(
			string key,
			Action action)
		{
			if (debounceTimers.TryGetValue(
				key,
				out var existingTimer))
			{
				existingTimer?.Dispose();
			}

			var timer = new Timer(
				state =>
					{
				action();

				if (debounceTimers.TryGetValue(
					key,
					out var t))
				{
					t?.Dispose();

					debounceTimers.Remove(key);
				}
			},
				null,
				settings.DebounceDelay,
				Timeout.Infinite);

			debounceTimers[key] = timer;
		}

		private bool ShouldIgnoreFile(string filePath)
		{
			if (filePath.EndsWith(settings.MetadataExtension))
			{
				return true;
			}

			if (settings.ExplicitlyIgnoredFiles != null
				&& settings
					.ExplicitlyIgnoredFiles
					.Contains(filePath))
			{
				return true;
			}

			if (settings.IgnorePatterns != null)
			{
				var fileName = Path.GetFileName(filePath);

				foreach (var pattern in settings.IgnorePatterns)
				{
					var regex = WildcardToRegex(pattern);

					if (regex.IsMatch(fileName))
					{
						return true;
					}
				}
			}

			return false;
		}

		private bool ShouldTrackFile(string filePath)
		{
			if (settings.TrackedExtensions == null
				|| settings
					.TrackedExtensions
					.Length == 0)
			{
				return true;
			}

			var extension = Path.GetExtension(filePath)?.TrimStart('.');

			return settings
				.TrackedExtensions
				.Contains(
					extension,
					StringComparer.OrdinalIgnoreCase);
		}

		private void EnsureMetadataExists(string filePath)
		{
			var metadataPath = GetMetadataPath(filePath);

			if (!File.Exists(metadataPath))
			{
				UpdateMetadata(filePath);
			}
		}

		private string GetMetadataPath(string filePath)
		{
			return filePath + settings.MetadataExtension;
		}

		private static Regex WildcardToRegex(string pattern)
		{
			var regexPattern = "^" + Regex.Escape(pattern)
				.Replace(
					"\\*",
					".*")
				.Replace(
					"\\?",
					".") + "$";

			return new Regex(
				regexPattern,
				RegexOptions.IgnoreCase);
		}

		public void Dispose()
		{
			if (isDisposed)
			{
				return;
			}

			StopWatching();

			isDisposed = true;
		}
	}
}
