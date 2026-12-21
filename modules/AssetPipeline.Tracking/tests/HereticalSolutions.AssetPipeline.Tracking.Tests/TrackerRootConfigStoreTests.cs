using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Tracking.Tests
{
	/// <summary>
	/// Tracker-root config persistence: default derivation, round-trips,
	/// load-or-create, malformed rejection, and schema-version guards.
	/// </summary>
	[TestFixture]
	public class TrackerRootConfigStoreTests
	{
		private string tempDir;

		private TrackerRootConfigStore store;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "apconfig_" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDir);

			store = new TrackerRootConfigStore();
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		[Test]
		public void CreateDefault_DerivesVfsPath_FromProjectRoot()
		{
			string projectRoot = Path.Combine(tempDir, "project");
			string folder = Path.Combine(projectRoot, "assets", "heroes");

			Directory.CreateDirectory(folder);

			TrackerRootConfig config = store.CreateDefault(folder, projectRoot);

			Assert.AreEqual("heroes", config.Name);
			StringAssert.EndsWith("assets/heroes", config.VfsPath.Replace('\\', '/'));
			Assert.IsTrue(config.AutoTrack);
			Assert.AreEqual(0, config.IgnorePatterns.Length);
			Assert.AreEqual(0, config.IncludePatterns.Length);
		}

		[Test]
		public void CreateDefault_FolderOutsideProjectRoot_UsesDefaultVfsPath()
		{
			string folder = Path.Combine(tempDir, "loose");

			Directory.CreateDirectory(folder);

			TrackerRootConfig config = store.CreateDefault(folder, Path.Combine(tempDir, "elsewhere"));

			Assert.AreEqual(AssetMetadata.DefaultVfsPath, config.VfsPath);
		}

		[Test]
		public void SaveLoad_RoundTrips()
		{
			string folder = Path.Combine(tempDir, "root");

			Directory.CreateDirectory(folder);

			var config = new TrackerRootConfig(
				"heroes",
				"chars",
				new[] { "*.tmp", "bin/*" },
				new[] { "keep.tmp" },
				false);

			store.Save(folder, config);

			Assert.IsTrue(store.TryLoad(folder, out TrackerRootConfig loaded));

			Assert.AreEqual("heroes", loaded.Name);
			Assert.AreEqual("chars", loaded.VfsPath);
			Assert.IsFalse(loaded.AutoTrack);
			CollectionAssert.AreEqual(config.IgnorePatterns, loaded.IgnorePatterns);
			CollectionAssert.AreEqual(config.IncludePatterns, loaded.IncludePatterns);
		}

		[Test]
		public void LoadOrCreate_MissingMarker_CreatesAndPersists()
		{
			string folder = Path.Combine(tempDir, "fresh");

			Directory.CreateDirectory(folder);

			TrackerRootConfig config = store.LoadOrCreate(folder, tempDir);

			Assert.IsTrue(File.Exists(Path.Combine(folder, AssetTracker.MarkerFileName)));

			string json = File.ReadAllText(Path.Combine(folder, AssetTracker.MarkerFileName));

			StringAssert.Contains("\"name\":\"fresh\"", json);
			StringAssert.Contains("\"autoTrack\":true", json);
			Assert.AreEqual("fresh", config.Name);
		}

		[Test]
		public void TryLoad_Throws_OnMalformedJson()
		{
			string folder = Path.Combine(tempDir, "broken");

			Directory.CreateDirectory(folder);

			File.WriteAllText(Path.Combine(folder, AssetTracker.MarkerFileName), "{ not json");

			Assert.Throws<TrackingMetadataFormatException>(() => store.TryLoad(folder, out _));
		}

		[Test]
		public void TryLoad_RejectsUnsupportedSchemaVersion()
		{
			string folder = Path.Combine(tempDir, "future");

			Directory.CreateDirectory(folder);

			File.WriteAllText(
				Path.Combine(folder, AssetTracker.MarkerFileName),
				"{\"version\":2,\"name\":\"x\",\"vfsPath\":\"default\",\"ignorePatterns\":[],\"includePatterns\":[],\"autoTrack\":true}");

			TrackingMetadataFormatException exception = Assert.Throws<TrackingMetadataFormatException>(
				() => store.TryLoad(folder, out _));

			StringAssert.Contains("unsupported schema version", exception.Message);
		}

		[Test]
		public void TryLoad_WrongMemberTypes_Throw()
		{
			string folder = Path.Combine(tempDir, "typed");

			Directory.CreateDirectory(folder);

			File.WriteAllText(
				Path.Combine(folder, AssetTracker.MarkerFileName),
				"{\"name\":42}");

			Assert.Throws<TrackingMetadataFormatException>(() => store.TryLoad(folder, out _));
		}
	}
}