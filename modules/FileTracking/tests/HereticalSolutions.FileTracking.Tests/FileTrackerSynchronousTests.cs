using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace HereticalSolutions.FileTracking.Tests
{
	[TestFixture]
	public class FileTrackerSynchronousTests
	{
		private const string KnownSha256OfAbc =
			"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

		private string tempDirectory;
		private FileTracker tracker;

		[SetUp]
		public void SetUp()
		{
			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"heretical-filetracking-tests",
				Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDirectory);
			tracker = new FileTracker();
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

		private string WriteFile(string name, string content)
		{
			var path = Path.Combine(tempDirectory, name);
			File.WriteAllText(path, content);
			return path;
		}

		private FileTrackerSettings TrackedTextSettings()
		{
			return new FileTrackerSettings
			{
				TrackedExtensions = new[] { "txt" },
				IgnorePatterns = new string[0],
				DebounceDelay = 50,
			};
		}

		[Test]
		public void StartWatching_MissingDirectory_ThrowsDirectoryNotFoundException()
		{
			var missing = Path.Combine(tempDirectory, "missing");

			Assert.That(
				() => tracker.StartWatching(missing, new FileTrackerSettings()),
				Throws.TypeOf<DirectoryNotFoundException>());
		}

		[Test]
		public void ScanAndInitialize_BeforeStartWatching_DoesNothing()
		{
			Assert.DoesNotThrow(() => tracker.ScanAndInitialize());
			Assert.That(Directory.GetFiles(tempDirectory), Has.Length.EqualTo(0));
		}

		[Test]
		public void StopWatching_BeforeStart_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => tracker.StopWatching());
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			tracker.Dispose();

			Assert.DoesNotThrow(() => tracker.Dispose());
		}

		[Test]
		public void UpdateMetadata_MissingFile_DoesNothing()
		{
			var missing = Path.Combine(tempDirectory, "missing.txt");

			Assert.DoesNotThrow(() => tracker.UpdateMetadata(missing));
			Assert.That(Directory.GetFiles(tempDirectory, "*.gmeta"), Has.Length.EqualTo(0));
		}

		[Test]
		public void HasFileChanged_UnknownFile_ReturnsTrue()
		{
			tracker.StartWatching(tempDirectory, TrackedTextSettings());

			Assert.That(
				tracker.HasFileChanged(Path.Combine(tempDirectory, "unknown.txt")),
				Is.True);
		}

		[Test]
		public void GetMetadata_UnknownFile_ReturnsNull()
		{
			tracker.StartWatching(tempDirectory, TrackedTextSettings());

			Assert.That(tracker.GetMetadata(Path.Combine(tempDirectory, "unknown.txt")), Is.Null);
		}

		[Test]
		public void MetadataReads_BeforeStartWatching_ThrowNullReferenceException()
		{
			// Characterization of the shipped contract: the settings field is only
			// assigned by StartWatching, so GetMetadata, HasFileChanged, and
			// UpdateMetadata (on an existing file) dereference it before watching
			// starts and throw. The module README's standalone HasFileChanged
			// snippet would hit this; recorded in the dossier.
			var path = WriteFile("a.txt", "alpha");

			Assert.That(() => tracker.GetMetadata(path), Throws.TypeOf<NullReferenceException>());
			Assert.That(() => tracker.HasFileChanged(path), Throws.TypeOf<NullReferenceException>());
			Assert.That(() => tracker.UpdateMetadata(path), Throws.TypeOf<NullReferenceException>());
		}

		[Test]
		public void ScanAndInitialize_CreatesMetadata_ForTrackedExtensionsOnly()
		{
			WriteFile("a.txt", "alpha");
			WriteFile("b.tmp", "beta");

			tracker.StartWatching(tempDirectory, TrackedTextSettings());
			tracker.ScanAndInitialize();

			Assert.That(File.Exists(Path.Combine(tempDirectory, "a.txt.gmeta")), Is.True);
			Assert.That(File.Exists(Path.Combine(tempDirectory, "b.tmp.gmeta")), Is.False);
		}

		[Test]
		public void ScanAndInitialize_RespectsIgnorePatterns()
		{
			WriteFile("a.txt", "alpha");
			WriteFile("skip.tmp", "beta");

			var settings = new FileTrackerSettings
			{
				TrackedExtensions = null,
				IgnorePatterns = new[] { "*.tmp" },
				DebounceDelay = 50,
			};
			tracker.StartWatching(tempDirectory, settings);
			tracker.ScanAndInitialize();

			Assert.That(File.Exists(Path.Combine(tempDirectory, "a.txt.gmeta")), Is.True);
			Assert.That(File.Exists(Path.Combine(tempDirectory, "skip.tmp.gmeta")), Is.False);
		}

		[Test]
		public void ScanAndInitialize_RespectsExplicitlyIgnoredFiles()
		{
			var path = WriteFile("a.txt", "alpha");

			var settings = new FileTrackerSettings
			{
				TrackedExtensions = new[] { "txt" },
				IgnorePatterns = new string[0],
				ExplicitlyIgnoredFiles = new HashSet<string> { path },
				DebounceDelay = 50,
			};
			tracker.StartWatching(tempDirectory, settings);
			tracker.ScanAndInitialize();

			Assert.That(File.Exists(path + ".gmeta"), Is.False);
		}

		[Test]
		public void ScanAndInitialize_SkipsMetadataFiles_OnRescan()
		{
			WriteFile("a.txt", "alpha");

			tracker.StartWatching(tempDirectory, TrackedTextSettings());
			tracker.ScanAndInitialize();
			tracker.ScanAndInitialize();

			Assert.That(Directory.GetFiles(tempDirectory, "*.gmeta"), Has.Length.EqualTo(1));
			Assert.That(File.Exists(Path.Combine(tempDirectory, "a.txt.gmeta.gmeta")), Is.False);
		}

		[Test]
		public void GetMetadata_AfterScan_ReturnsHashAndPath()
		{
			WriteFile("a.txt", "abc");

			var settings = TrackedTextSettings();
			settings.MetadataDefinition.TrackFileSize = true;
			tracker.StartWatching(tempDirectory, settings);
			tracker.ScanAndInitialize();

			var scanned = Directory.GetFiles(tempDirectory, "a.txt")[0];
			var metadata = tracker.GetMetadata(scanned);

			Assert.That(metadata, Is.Not.Null);
			Assert.That(metadata.FilePath, Is.EqualTo(scanned));
			Assert.That(metadata.FileHash, Is.EqualTo(KnownSha256OfAbc));
			Assert.That(metadata.LastModified, Is.Not.EqualTo(default(DateTime)));
			Assert.That(metadata.FileSize, Is.EqualTo(3));
		}

		[Test]
		public void HasFileChanged_AfterScan_FalseUntilContentChanges()
		{
			var path = WriteFile("a.txt", "alpha");

			tracker.StartWatching(tempDirectory, TrackedTextSettings());
			tracker.ScanAndInitialize();

			Assert.That(tracker.HasFileChanged(path), Is.False);

			File.WriteAllText(path, "altered");
			Assert.That(tracker.HasFileChanged(path), Is.True);

			tracker.UpdateMetadata(path);
			Assert.That(tracker.HasFileChanged(path), Is.False);
		}

		[Test]
		public void HasFileChanged_WithoutHashTracking_AlwaysReportsChanged()
		{
			// Characterization of the shipped behavior: with TrackFileHash = false the
			// stored FileHash stays null, and HasFileChanged compares the current hash
			// against null, so it reports "changed" for every existing file.
			var path = WriteFile("a.txt", "alpha");

			var settings = new FileTrackerSettings
			{
				TrackedExtensions = new[] { "txt" },
				IgnorePatterns = new string[0],
				MetadataDefinition = new MetadataDefinition { TrackFileHash = false },
				DebounceDelay = 50,
			};
			tracker.StartWatching(tempDirectory, settings);
			tracker.ScanAndInitialize();

			Assert.That(tracker.HasFileChanged(path), Is.True);
		}

		[Test]
		public void UpdateMetadata_MergesCallerCustomData()
		{
			var path = WriteFile("a.txt", "alpha");

			tracker.StartWatching(tempDirectory, TrackedTextSettings());
			tracker.UpdateMetadata(
				path,
				new Dictionary<string, object> { ["templateHash"] = "abc" });

			var metadata = FileMetadata.Load(path + ".gmeta");

			Assert.That(metadata, Is.Not.Null);
			Assert.That(metadata.CustomData["templateHash"].ToString(), Is.EqualTo("abc"));
		}

		[Test]
		public void UpdateMetadata_UsesMetadataDefinitionCustomFields()
		{
			var path = WriteFile("a.txt", "alpha");

			var settings = TrackedTextSettings();
			settings.MetadataDefinition.CustomFields["generatedBy"] = "FileTrackingTests";
			tracker.StartWatching(tempDirectory, settings);
			tracker.UpdateMetadata(path);

			var metadata = FileMetadata.Load(path + ".gmeta");

			Assert.That(metadata, Is.Not.Null);
			Assert.That(
				metadata.CustomData["generatedBy"].ToString(),
				Is.EqualTo("FileTrackingTests"));
		}

		[Test]
		public void MetadataFile_UsesConfiguredExtension()
		{
			WriteFile("a.txt", "alpha");

			var settings = TrackedTextSettings();
			settings.MetadataExtension = ".mymeta";
			tracker.StartWatching(tempDirectory, settings);
			tracker.ScanAndInitialize();

			Assert.That(File.Exists(Path.Combine(tempDirectory, "a.txt.mymeta")), Is.True);
			Assert.That(File.Exists(Path.Combine(tempDirectory, "a.txt.gmeta")), Is.False);
		}
	}
}