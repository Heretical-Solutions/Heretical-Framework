using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Unity.Editor.Tests
{
	/// <summary>
	/// Stage 9 EditMode tests: <see cref="AssetPipelineSettings"/> persistence
	/// and the Q7 default-false invariant (build deduplication is strictly
	/// opt-in — a fresh, missing, or corrupt settings file must resolve to
	/// "do not exclude").
	/// </summary>
	[TestFixture]
	public class EditorSettingsPersistenceTests
	{
		private string tempDir;

		private string projectSettingsDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3settings-" + Guid.NewGuid().ToString("N"));

			projectSettingsDir = Path.Combine(tempDir, "ProjectSettings");
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		[Test]
		public void FreshInstance_ExcludeTrackedSourcesFromBuilds_IsFalse()
		{
			var settings = new AssetPipelineSettings();

			Assert.IsFalse(settings.ExcludeTrackedSourcesFromBuilds,
				"Q7 invariant: deduplication is strictly opt-in — the default must be false");
		}

		[Test]
		public void Load_MissingFile_ReturnsDefaults_WithFalseExclusion()
		{
			string error;

			AssetPipelineSettings settings = AssetPipelineSettings.Load(projectSettingsDir, out error);

			Assert.IsNull(error, "a missing settings file is not an error");
			Assert.IsFalse(settings.ExcludeTrackedSourcesFromBuilds);
			Assert.AreEqual(string.Empty, settings.DerivedCacheDirectory);
			Assert.AreEqual(string.Empty, settings.BakeOutputDirectory);
		}

		[Test]
		public void SaveLoad_RoundTrips_AllFields()
		{
			var settings = new AssetPipelineSettings
			{
				ExcludeTrackedSourcesFromBuilds = true,
				DerivedCacheDirectory = "/tmp/custom-cache",
				BakeOutputDirectory = "/tmp/custom-baked",
			};

			settings.Save(projectSettingsDir);

			Assert.IsTrue(File.Exists(AssetPipelineSettings.GetFilePath(projectSettingsDir)));

			string error;

			AssetPipelineSettings loaded = AssetPipelineSettings.Load(projectSettingsDir, out error);

			Assert.IsNull(error);
			Assert.IsTrue(loaded.ExcludeTrackedSourcesFromBuilds, "the opt-in must survive a round trip");
			Assert.AreEqual("/tmp/custom-cache", loaded.DerivedCacheDirectory);
			Assert.AreEqual("/tmp/custom-baked", loaded.BakeOutputDirectory);
		}

		[Test]
		public void RoundTrip_IsDeterministic_ByteIdenticalJson()
		{
			var settings = new AssetPipelineSettings
			{
				ExcludeTrackedSourcesFromBuilds = true,
				DerivedCacheDirectory = "some/path",
			};

			string first = settings.ToJson();
			string second = settings.ToJson();

			Assert.AreEqual(first, second, "settings serialization must be deterministic");

			StringAssert.Contains("\"version\":1", first);
		}

		[Test]
		public void Load_CorruptFile_ReturnsDefaults_WithFalseExclusion()
		{
			Directory.CreateDirectory(projectSettingsDir);

			File.WriteAllText(
				AssetPipelineSettings.GetFilePath(projectSettingsDir),
				"{ this is not json !!!");

			string error;

			AssetPipelineSettings settings = AssetPipelineSettings.Load(projectSettingsDir, out error);

			Assert.IsNotNull(error, "corrupt JSON must surface a diagnostic");
			Assert.IsFalse(settings.ExcludeTrackedSourcesFromBuilds,
				"corrupt settings must fail safe: nothing excluded");
		}

		[Test]
		public void Load_WrongMemberType_ReturnsDefaults_WithFalseExclusion()
		{
			Directory.CreateDirectory(projectSettingsDir);

			File.WriteAllText(
				AssetPipelineSettings.GetFilePath(projectSettingsDir),
				"{\"version\":1,\"excludeTrackedSourcesFromBuilds\":\"yes\"}");

			string error;

			AssetPipelineSettings settings = AssetPipelineSettings.Load(projectSettingsDir, out error);

			Assert.IsNotNull(error);
			Assert.IsFalse(settings.ExcludeTrackedSourcesFromBuilds,
				"a malformed opt-in flag must resolve to false");
		}

		[Test]
		public void Load_NewerVersion_ReturnsDefaults_WithFalseExclusion()
		{
			Directory.CreateDirectory(projectSettingsDir);

			File.WriteAllText(
				AssetPipelineSettings.GetFilePath(projectSettingsDir),
				"{\"version\":99,\"excludeTrackedSourcesFromBuilds\":true}");

			string error;

			AssetPipelineSettings settings = AssetPipelineSettings.Load(projectSettingsDir, out error);

			Assert.IsNotNull(error, "a newer schema version must be reported");
			Assert.IsFalse(settings.ExcludeTrackedSourcesFromBuilds,
				"an unknown settings schema must fail safe: nothing excluded");
		}

		[Test]
		public void FromJson_UnknownMembers_AreIgnored()
		{
			string error;

			AssetPipelineSettings settings = AssetPipelineSettings.FromJson(
				"{\"version\":1,\"someFutureSetting\":[1,2,3],\"excludeTrackedSourcesFromBuilds\":true}",
				out error);

			Assert.IsNull(error);
			Assert.IsTrue(settings.ExcludeTrackedSourcesFromBuilds,
				"forward compatibility: unknown members must not break the known ones");
		}

		[Test]
		public void Save_CreatesMissingDirectory()
		{
			Assert.IsFalse(Directory.Exists(projectSettingsDir));

			new AssetPipelineSettings().Save(projectSettingsDir);

			Assert.IsTrue(File.Exists(AssetPipelineSettings.GetFilePath(projectSettingsDir)));

			AssetPipelineSettings loaded = AssetPipelineSettings.Load(projectSettingsDir);

			Assert.IsFalse(loaded.ExcludeTrackedSourcesFromBuilds);
		}
	}
}
