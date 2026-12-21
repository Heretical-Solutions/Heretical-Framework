using System;
using System.IO;
using System.Threading;
using NUnit.Framework;

namespace HereticalSolutions.FileTracking.Tests
{
	[TestFixture]
	public class FileTrackerWatcherTests
	{
		private static readonly TimeSpan WatchTimeout = TimeSpan.FromSeconds(15);

		private string tempDirectory;
		private FileTracker tracker;

		private volatile FileChangeEvent receivedCreated;
		private volatile FileChangeEvent receivedModified;
		private volatile FileChangeEvent receivedDeleted;
		private volatile FileChangeEvent receivedMoved;
		private int ignoredEventCount;

		[SetUp]
		public void SetUp()
		{
			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"heretical-filetracking-tests",
				Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDirectory);
			tracker = new FileTracker();

			// Reset all event-capture state explicitly so no test can observe a
			// value captured by an earlier test (fixture instance lifetimes are an
			// NUnit implementation detail; the reset is correct under either).
			receivedCreated = null;
			receivedModified = null;
			receivedDeleted = null;
			receivedMoved = null;
			ignoredEventCount = 0;
		}

		[TearDown]
		public void TearDown()
		{
			tracker?.Dispose();

			if (Directory.Exists(tempDirectory))
			{
				Directory.Delete(tempDirectory, true);
			}
		}

		private FileTrackerSettings WatchSettings()
		{
			return new FileTrackerSettings
			{
				TrackedExtensions = new[] { "txt" },
				IgnorePatterns = new string[0],
				AutoGenerateMetadata = true,
				Recursive = true,
				DebounceDelay = 50,
			};
		}

		private static void WaitFor(Func<bool> condition, string message)
		{
			var deadline = DateTime.UtcNow + WatchTimeout;

			while (DateTime.UtcNow < deadline)
			{
				if (condition())
				{
					return;
				}

				Thread.Sleep(50);
			}

			Assert.Fail(message + " (timed out after " + WatchTimeout.TotalSeconds + "s)");
		}

		[Test]
		public void FileCreation_AutoGeneratesMetadata_AndSurfacesAsModified_NotCreated()
		{
			// Characterization of the carried debounce-collapse behavior: .NET fires
			// both a created and a changed notification for every file creation
			// (verified empirically on the verification host), and the source's
			// per-path debounce cancels the created callback when the changed event
			// arrives, so a new file surfaces as OnFileModified with auto-generated
			// metadata; OnFileCreated never fires for file creation. Recorded in the
			// dossier.
			tracker.OnFileCreated += change => receivedCreated = change;
			tracker.OnFileModified += change => receivedModified = change;
			tracker.StartWatching(tempDirectory, WatchSettings());

			var path = Path.Combine(tempDirectory, "created.txt");
			File.WriteAllText(path, "hello");

			WaitFor(() => receivedModified != null, "the new file did not surface as OnFileModified");

			Assert.That(receivedModified.Type, Is.EqualTo(FileChangeEvent.ChangeType.Modified));
			Assert.That(receivedModified.FilePath, Is.EqualTo(path));
			Assert.That(receivedModified.Metadata, Is.Not.Null);
			Assert.That(File.Exists(path + ".gmeta"), Is.True);

			Thread.Sleep(300);
			Assert.That(
				receivedCreated,
				Is.Null,
				"OnFileCreated must not fire for file creation (per-path debounce collapse)");
		}

		[Test]
		public void OnFileModified_FiresWhenContentChanges()
		{
			var path = Path.Combine(tempDirectory, "modified.txt");
			File.WriteAllText(path, "alpha");

			tracker.StartWatching(tempDirectory, WatchSettings());
			tracker.ScanAndInitialize();

			tracker.OnFileModified += change => receivedModified = change;
			File.WriteAllText(path, "beta");

			WaitFor(() => receivedModified != null, "OnFileModified did not fire");

			Assert.That(receivedModified.Type, Is.EqualTo(FileChangeEvent.ChangeType.Modified));
			Assert.That(receivedModified.FilePath, Is.EqualTo(path));
			Assert.That(receivedModified.Metadata, Is.Not.Null);
		}

		[Test]
		public void OnFileDeleted_FiresAndRemovesMetadata()
		{
			var path = Path.Combine(tempDirectory, "deleted.txt");
			File.WriteAllText(path, "alpha");

			tracker.StartWatching(tempDirectory, WatchSettings());
			tracker.ScanAndInitialize();
			Assert.That(File.Exists(path + ".gmeta"), Is.True);

			tracker.OnFileDeleted += change => receivedDeleted = change;
			File.Delete(path);

			WaitFor(() => receivedDeleted != null, "OnFileDeleted did not fire");

			Assert.That(receivedDeleted.Type, Is.EqualTo(FileChangeEvent.ChangeType.Deleted));
			Assert.That(receivedDeleted.FilePath, Is.EqualTo(path));
			WaitFor(() => !File.Exists(path + ".gmeta"), "the metadata sidecar was not removed");
			Assert.That(tracker.GetMetadata(path), Is.Null);
		}

		[Test]
		public void OnFileMoved_FiresWithOldAndNewPaths()
		{
			var oldPath = Path.Combine(tempDirectory, "old.txt");
			var newPath = Path.Combine(tempDirectory, "new.txt");
			File.WriteAllText(oldPath, "alpha");

			tracker.StartWatching(tempDirectory, WatchSettings());
			tracker.ScanAndInitialize();
			Assert.That(File.Exists(oldPath + ".gmeta"), Is.True);

			tracker.OnFileMoved += change => receivedMoved = change;
			File.Move(oldPath, newPath);

			WaitFor(() => receivedMoved != null, "OnFileMoved did not fire");

			Assert.That(receivedMoved.Type, Is.EqualTo(FileChangeEvent.ChangeType.Moved));
			Assert.That(receivedMoved.FilePath, Is.EqualTo(newPath));
			Assert.That(receivedMoved.OldFilePath, Is.EqualTo(oldPath));
			WaitFor(
				() => File.Exists(newPath + ".gmeta") && !File.Exists(oldPath + ".gmeta"),
				"the metadata sidecar was not moved");
		}

		[Test]
		public void IgnoredFiles_DoNotFireEventsWhileTrackedFilesDo()
		{
			var controlModified = new ManualResetEventSlim(false);

			tracker.OnFileModified += change =>
			{
				if (change.FilePath.EndsWith(".tmp", StringComparison.Ordinal))
				{
					Interlocked.Increment(ref ignoredEventCount);
				}
				else
				{
					controlModified.Set();
				}
			};

			var settings = WatchSettings();
			settings.TrackedExtensions = null;
			settings.IgnorePatterns = new[] { "*.tmp" };
			tracker.StartWatching(tempDirectory, settings);

			File.WriteAllText(Path.Combine(tempDirectory, "ignored.tmp"), "x");
			Thread.Sleep(1000);
			Assert.That(Volatile.Read(ref ignoredEventCount), Is.EqualTo(0));

			File.WriteAllText(Path.Combine(tempDirectory, "control.txt"), "y");
			Assert.That(
				controlModified.Wait(WatchTimeout),
				Is.True,
				"the control file did not surface as OnFileModified (watcher not alive)");

			Thread.Sleep(200);
			Assert.That(Volatile.Read(ref ignoredEventCount), Is.EqualTo(0));
		}

		[Test]
		public void DirectoryCreation_DoesNotFireCreatedEvent()
		{
			var fired = new ManualResetEventSlim(false);

			tracker.OnFileCreated += change => fired.Set();

			var settings = WatchSettings();
			settings.TrackedExtensions = null;
			tracker.StartWatching(tempDirectory, settings);

			Directory.CreateDirectory(Path.Combine(tempDirectory, "subdir"));
			Thread.Sleep(1000);

			Assert.That(fired.IsSet, Is.False);
		}
	}
}