using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Tracking;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Tracking.Tests
{
	/// <summary>
	/// Scan-on-demand tracker lifecycle tests: registration, classification
	/// (Created/Updated/Moved/Renamed/Deleted), guid preservation, locked VFS
	/// paths, orphan cleanup, duplicate detection. Temp-file based,
	/// deterministic (temp dirs are unique per test via guid).
	///
	/// Covers Renamed emission, rename-vs-move disambiguation, and duplicate
	/// (vfsPath, pathInsideVFS) detection alongside the basic lifecycle.
	/// </summary>
	[TestFixture]
	public class AssetTrackerLifecycleTests
	{
		private string tempRoot;

		private AssetTracker tracker;

		private List<AssetChangeEvent> drained;

		[SetUp]
		public void SetUp()
		{
			tempRoot = Path.Combine(Path.GetTempPath(), "ap3track_" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempRoot);

			tracker = new AssetTracker(projectRootPath: tempRoot);

			drained = new List<AssetChangeEvent>();

			tracker.Events.OnEvent += e => drained.Add(e);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempRoot))
				Directory.Delete(tempRoot, true);
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private string CreateTrackerRoot(string name = "root")
		{
			string dir = Path.Combine(tempRoot, name);

			Directory.CreateDirectory(dir);

			File.WriteAllText(Path.Combine(dir, AssetTracker.MarkerFileName), string.Empty);

			return dir;
		}

		private static string WriteFile(string dir, string name, string content = "data")
		{
			string path = Path.Combine(dir, name);

			File.WriteAllText(path, content);

			return path;
		}

		private void ScanAndDrain()
		{
			drained.Clear();

			tracker.Scan();

			tracker.Events.Drain();
		}

		private static AssetChangeEvent FindEvent(
			List<AssetChangeEvent> events,
			AssetChangeKind kind,
			string filePath = null)
		{
			for (int i = 0; i < events.Count; i++)
			{
				if (events[i].Kind != kind)
					continue;

				if (filePath != null && events[i].FilePath != filePath)
					continue;

				return events[i];
			}

			return default(AssetChangeEvent);
		}

		// --------------------------------------------------------------
		// Registration
		// --------------------------------------------------------------

		[Test]
		public void RegisterTrackerRoot_Fails_WithoutMarker()
		{
			string dir = Path.Combine(tempRoot, "nomarker");

			Directory.CreateDirectory(dir);

			Assert.IsFalse(tracker.TryRegisterTrackerRoot(dir, out _));
		}

		[Test]
		public void RegisterTrackerRoot_Succeeds_WithMarker()
		{
			string dir = CreateTrackerRoot();

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(dir, out TrackerRoot root));

			Assert.AreEqual(AssetTracker.NormalizePath(dir), root.Path);
		}

		[Test]
		public void RegisterTrackerRoot_WritesDefaultConfig_WhenMarkerEmpty()
		{
			string dir = CreateTrackerRoot();

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(dir, out TrackerRoot root));

			Assert.AreEqual("root", root.Config.Name);
			Assert.IsTrue(root.Config.AutoTrack);

			// Default VFS path derives from the project root.
			Assert.AreEqual("root", root.Config.VfsPath);

			// The config was persisted back into the marker file.
			string json = File.ReadAllText(Path.Combine(dir, AssetTracker.MarkerFileName));

			StringAssert.Contains("\"name\":\"root\"", json);
		}

		[Test]
		public void RegisterTrackerRoot_LoadsConfig_FromMarker()
		{
			string dir = Path.Combine(tempRoot, "configured");

			Directory.CreateDirectory(dir);

			File.WriteAllText(
				Path.Combine(dir, AssetTracker.MarkerFileName),
				"{\"name\":\"heroes\",\"vfsPath\":\"chars\",\"ignorePatterns\":[\"*.tmp\"],\"includePatterns\":[\"keep.tmp\"],\"autoTrack\":false}");

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(dir, out TrackerRoot root));

			Assert.AreEqual("heroes", root.Config.Name);
			Assert.AreEqual("chars", root.Config.VfsPath);
			Assert.IsFalse(root.Config.AutoTrack);
			Assert.IsFalse(root.Rules.ShouldTrack("cache.tmp"));
			Assert.IsTrue(root.Rules.ShouldTrack("keep.tmp"));
		}

		[Test]
		public void UnregisterTrackerRoot_ClearsTrackingState()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			WriteFile(dir, "a.txt", "a");

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);

			Assert.IsTrue(tracker.TryUnregisterTrackerRoot(dir));

			// Re-registering must NOT auto-adopt the left-behind metadata
			// silently as "no change" — it seeds from disk but the file was
			// never scanned while registered, so no event fires for it.
			Assert.IsTrue(tracker.TryRegisterTrackerRoot(dir, out _));

			ScanAndDrain();

			Assert.AreEqual(0, drained.Count);
		}

		// --------------------------------------------------------------
		// Created / Updated / Deleted
		// --------------------------------------------------------------

		[Test]
		public void AutoTrack_CreatesMetadata_ForNewFile()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "hero.fbx", "mesh");

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Created, drained[0].Kind);
			Assert.IsNotNull(drained[0].Metadata);
			Assert.IsTrue(File.Exists(file + AssetMetadataStore.MetaExtension));
		}

		[Test]
		public void AutoTrack_Disabled_LeavesNewFilesUntracked()
		{
			string dir = Path.Combine(tempRoot, "noauto");

			Directory.CreateDirectory(dir);

			File.WriteAllText(
				Path.Combine(dir, AssetTracker.MarkerFileName),
				"{\"autoTrack\":false}");

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "hero.fbx", "mesh");

			ScanAndDrain();

			Assert.AreEqual(0, drained.Count);
			Assert.IsFalse(File.Exists(file + AssetMetadataStore.MetaExtension));
		}

		[Test]
		public void Scan_NoChanges_NoEvents()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			WriteFile(dir, "hero.fbx", "mesh");

			ScanAndDrain();
			ScanAndDrain();

			Assert.AreEqual(0, drained.Count);
		}

		[Test]
		public void Update_RecomputesHash_AndPersists()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "data.bin", "v1");

			ScanAndDrain();

			File.WriteAllText(file, "v2");

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Updated, drained[0].Kind);

			AssetMetadata meta = tracker.GetMetadata(file);

			Assert.AreEqual(AssetHasher.ComputeHash(file), meta.ContentHash);

			// Persisted to disk.
			Assert.IsTrue(tracker.MetadataStore.TryLoad(file, out AssetMetadata onDisk));
			Assert.AreEqual(meta.ContentHash, onDisk.ContentHash);
		}

		[Test]
		public void Delete_RemovesMetadata_EmitsDeletedEvent()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "temp.bin", "x");

			ScanAndDrain();

			Guid guid = tracker.GetMetadata(file).Guid;

			File.Delete(file);

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Deleted, drained[0].Kind);
			Assert.AreEqual(guid, drained[0].Metadata.Guid);
			Assert.IsFalse(File.Exists(file + AssetMetadataStore.MetaExtension));
		}

		// --------------------------------------------------------------
		// Move / Rename
		// --------------------------------------------------------------

		[Test]
		public void Move_WithMetadata_PreservesGuid_UpdatesVfsPath()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "hero.fbx", "mesh");

			ScanAndDrain();

			Guid oldGuid = tracker.GetMetadata(file).Guid;

			string sub = Path.Combine(dir, "sub");

			Directory.CreateDirectory(sub);

			string newPath = Path.Combine(sub, "hero.fbx");

			File.Move(file, newPath);
			File.Move(
				file + AssetMetadataStore.MetaExtension,
				newPath + AssetMetadataStore.MetaExtension);

			ScanAndDrain();

			AssetChangeEvent moveEvent = FindEvent(drained, AssetChangeKind.Moved, newPath);

			Assert.AreEqual(AssetChangeKind.Moved, moveEvent.Kind);
			Assert.AreEqual(oldGuid, moveEvent.Metadata.Guid);
			Assert.AreEqual(AssetTracker.NormalizePath(file), moveEvent.OldFilePath);

			AssetMetadata meta = tracker.GetMetadata(newPath);

			Assert.AreEqual(oldGuid, meta.Guid);
			StringAssert.Contains("sub/hero.fbx", meta.PathInsideVFS);
		}

		[Test]
		public void Move_LockedVfsPath_KeepsCoordinate()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "locked.fbx", "data");

			ScanAndDrain();

			// Lock the VFS coordinate on disk, then reload the tracker's live
			// state so the scan sees the locked flag.
			tracker.MetadataStore.Save(file, tracker.GetMetadata(file).WithVfsPathLocked(true));

			string oldPathInside = tracker.GetMetadata(file).PathInsideVFS;

			tracker.TryUnregisterTrackerRoot(dir);
			tracker.TryRegisterTrackerRoot(dir, out _);

			tracker.MetadataStore.TryLoad(file, out AssetMetadata lockedMeta);
			Assert.IsTrue(lockedMeta.IsVfsPathLocked);

			string sub = Path.Combine(dir, "sub");

			Directory.CreateDirectory(sub);

			string newPath = Path.Combine(sub, "locked.fbx");

			File.Move(file, newPath);
			File.Move(
				file + AssetMetadataStore.MetaExtension,
				newPath + AssetMetadataStore.MetaExtension);

			ScanAndDrain();

			AssetMetadata newMeta = tracker.GetMetadata(newPath);

			Assert.AreEqual(oldPathInside, newMeta.PathInsideVFS);
		}

		[Test]
		public void Rename_InSameFolder_EmitsRenamed_PreservesGuid()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "old.txt", "data");

			ScanAndDrain();

			Guid oldGuid = tracker.GetMetadata(file).Guid;

			string newPath = Path.Combine(dir, "new.txt");

			File.Move(file, newPath);
			File.Move(
				file + AssetMetadataStore.MetaExtension,
				newPath + AssetMetadataStore.MetaExtension);

			ScanAndDrain();

			AssetChangeEvent renamed = FindEvent(drained, AssetChangeKind.Renamed, newPath);

			Assert.AreEqual(AssetChangeKind.Renamed, renamed.Kind);
			Assert.AreEqual(AssetTracker.NormalizePath(file), renamed.OldFilePath);
			Assert.AreEqual(oldGuid, renamed.Metadata.Guid);

			Assert.AreEqual(0, drained.FindAll(e => e.Kind == AssetChangeKind.Moved).Count);
			Assert.AreEqual(0, drained.FindAll(e => e.Kind == AssetChangeKind.Created).Count);
			Assert.AreEqual(0, drained.FindAll(e => e.Kind == AssetChangeKind.Deleted).Count);

			AssetMetadata meta = tracker.GetMetadata(newPath);

			Assert.AreEqual(oldGuid, meta.Guid);
			Assert.AreEqual("/new.txt", meta.PathInsideVFS);
		}

		[Test]
		public void Move_DifferentFolder_EmitsMoved_NotRenamed()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "hero.txt", "data");

			ScanAndDrain();

			string sub = Path.Combine(dir, "sub");

			Directory.CreateDirectory(sub);

			string newPath = Path.Combine(sub, "hero.txt");

			File.Move(file, newPath);
			File.Move(
				file + AssetMetadataStore.MetaExtension,
				newPath + AssetMetadataStore.MetaExtension);

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Moved, drained[0].Kind);
		}

		[Test]
		public void Relocation_WithoutMetadata_PreservesGuid_ViaHash()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "bare.txt", "identical-content");

			ScanAndDrain();

			Guid oldGuid = tracker.GetMetadata(file).Guid;

			// Move ONLY the file; the .assetmeta stays behind.
			string newPath = Path.Combine(dir, "bare2.txt");

			File.Move(file, newPath);

			ScanAndDrain();

			AssetChangeEvent renamed = FindEvent(drained, AssetChangeKind.Renamed, newPath);

			Assert.AreEqual(AssetChangeKind.Renamed, renamed.Kind);
			Assert.AreEqual(oldGuid, renamed.Metadata.Guid);

			// The orphaned .assetmeta at the old path is cleaned up.
			Assert.IsFalse(File.Exists(file + AssetMetadataStore.MetaExtension));
		}

		[Test]
		public void Relocation_NoMatchingContent_FallsBack_ToDeletedPlusCreated()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "gone.txt", "v1");

			ScanAndDrain();

			// Delete the file AND its metadata, and create a different file.
			File.Delete(file);
			File.Delete(file + AssetMetadataStore.MetaExtension);

			string replacement = WriteFile(dir, "newfile.txt", "different-content");

			ScanAndDrain();

			AssetChangeEvent deleted = FindEvent(drained, AssetChangeKind.Deleted, file);
			AssetChangeEvent created = FindEvent(drained, AssetChangeKind.Created, replacement);

			Assert.AreEqual(AssetChangeKind.Deleted, deleted.Kind);
			Assert.AreEqual(AssetChangeKind.Created, created.Kind);
		}

		[Test]
		public void Copy_WithoutMetadata_GetsFreshGuid()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "orig.txt", "content");

			ScanAndDrain();

			string copyPath = Path.Combine(dir, "copy.txt");

			File.Copy(file, copyPath);

			ScanAndDrain();

			// The original is untouched, so the copy cannot pair with any
			// deletion — it is a creation with a fresh guid.
			AssetChangeEvent created = FindEvent(drained, AssetChangeKind.Created, copyPath);

			Assert.AreEqual(AssetChangeKind.Created, created.Kind);

			Guid origGuid = tracker.GetMetadata(file).Guid;
			Guid copyGuid = tracker.GetMetadata(copyPath).Guid;

			Assert.AreNotEqual(origGuid, copyGuid);
		}

		[Test]
		public void Copy_WithMetadata_GetsFreshGuid_OriginalUntouched()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "orig.txt", "content");

			ScanAndDrain();

			// Copy BOTH the file and its .assetmeta — a guid collision on disk.
			string copyPath = Path.Combine(dir, "copy.txt");

			File.Copy(file, copyPath);
			File.Copy(
				file + AssetMetadataStore.MetaExtension,
				copyPath + AssetMetadataStore.MetaExtension);

			ScanAndDrain();

			Guid origGuid = tracker.GetMetadata(file).Guid;
			Guid copyGuid = tracker.GetMetadata(copyPath).Guid;

			// The copy claims the original's guid; the tracker must re-mint the
			// copy's guid (guids are unique per tracked file).
			Assert.AreNotEqual(origGuid, copyGuid);

			// Original's metadata on disk is untouched.
			tracker.MetadataStore.TryLoad(file, out AssetMetadata origMeta);
			Assert.AreEqual(origGuid, origMeta.Guid);
		}

		// --------------------------------------------------------------
		// Walk behavior
		// --------------------------------------------------------------

		[Test]
		public void Scan_SkipsNestedTrackerRoots()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string nested = Path.Combine(dir, "nested");

			Directory.CreateDirectory(nested);

			File.WriteAllText(Path.Combine(nested, AssetTracker.MarkerFileName), string.Empty);

			WriteFile(nested, "inner.txt", "inner");

			ScanAndDrain();

			// Only the outer root is registered; the nested root's files are
			// not tracked by it.
			Assert.AreEqual(0, drained.Count);
			Assert.IsFalse(File.Exists(
				Path.Combine(nested, "inner.txt") + AssetMetadataStore.MetaExtension));
		}

		[Test]
		public void Scan_RemovesOrphanedMetadata_ForMissingFiles()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = WriteFile(dir, "orphan.txt", "data");

			ScanAndDrain();

			Assert.IsTrue(File.Exists(file + AssetMetadataStore.MetaExtension));

			// Delete the file but leave the .assetmeta behind.
			File.Delete(file);

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Deleted, drained[0].Kind);
			Assert.IsFalse(File.Exists(file + AssetMetadataStore.MetaExtension));
		}

		// --------------------------------------------------------------
		// Duplicate detection
		// --------------------------------------------------------------

		[Test]
		public void DuplicateVfsPath_SameCoordinate_Throws()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string a = WriteFile(dir, "a.txt", "a");
			string b = WriteFile(dir, "b.txt", "b");

			ScanAndDrain();

			// Pin both files to the same archive coordinate.
			tracker.MetadataStore.Save(
				a,
				tracker.GetMetadata(a).WithVfsLocation("arch", "/same.txt"));

			tracker.MetadataStore.Save(
				b,
				tracker.GetMetadata(b).WithVfsLocation("arch", "/same.txt"));

			// Reload the pinned coordinates into the live state.
			tracker.TryUnregisterTrackerRoot(dir);
			tracker.TryRegisterTrackerRoot(dir, out _);

			Assert.Throws<DuplicateVfsPathException>(() => tracker.Scan());
		}

		[Test]
		public void DuplicateVfsPath_SamePathInside_DifferentArchives_Allowed()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string a = WriteFile(dir, "a.txt", "a");
			string b = WriteFile(dir, "b.txt", "b");

			ScanAndDrain();

			// Same pathInsideVFS, different archives: the composite
			// (vfsPath, pathInsideVFS) key allows this; keying on
			// pathInsideVFS alone would throw here.
			tracker.MetadataStore.Save(
				a,
				tracker.GetMetadata(a).WithVfsLocation("archA", "/same.txt"));

			tracker.MetadataStore.Save(
				b,
				tracker.GetMetadata(b).WithVfsLocation("archB", "/same.txt"));

			tracker.TryUnregisterTrackerRoot(dir);
			tracker.TryRegisterTrackerRoot(dir, out _);

			Assert.DoesNotThrow(() => tracker.Scan());
		}
	}

	/// <summary>
	/// Gitignore-style rule matching tests (ports AssetWatcherRulesTests).
	/// </summary>
	[TestFixture]
	public class TrackingRulesTests
	{
		[Test]
		public void DefaultRules_IgnoreMetaFiles()
		{
			var rules = new TrackingRules();

			Assert.IsFalse(rules.ShouldTrack("hero.fbx.meta"));
			Assert.IsFalse(rules.ShouldTrack("hero.fbx.assetmeta"));
		}

		[Test]
		public void DefaultRules_IgnoreTrackerRoot()
		{
			var rules = new TrackingRules();

			Assert.IsFalse(rules.ShouldTrack(".tracker-root"));
		}

		[Test]
		public void DefaultRules_TrackNormalFiles()
		{
			var rules = new TrackingRules();

			Assert.IsTrue(rules.ShouldTrack("hero.fbx"));
			Assert.IsTrue(rules.ShouldTrack("textures/skin.png"));
		}

		[Test]
		public void CustomExclude_PatternExcludesFiles()
		{
			var rules = new TrackingRules();

			rules.Exclude("*.tmp");

			Assert.IsFalse(rules.ShouldTrack("cache.tmp"));
			Assert.IsTrue(rules.ShouldTrack("hero.fbx"));
		}

		[Test]
		public void Include_OverridesExclude()
		{
			var rules = new TrackingRules();

			rules.Exclude("*.tmp");
			rules.Include("keep.tmp");

			Assert.IsTrue(rules.ShouldTrack("keep.tmp"));
			Assert.IsFalse(rules.ShouldTrack("other.tmp"));
		}

		[Test]
		public void Exclude_FolderPattern()
		{
			var rules = new TrackingRules();

			rules.Exclude("bin/*");

			Assert.IsFalse(rules.ShouldTrack("bin/cache.dat"));
			Assert.IsTrue(rules.ShouldTrack("src/cache.dat"));
		}

		[Test]
		public void Exclude_FileNamePattern_MatchesAtAnyDepth()
		{
			var rules = new TrackingRules();

			rules.Exclude("*.tmp");

			// Gitignore convention: slash-free patterns match the file name.
			Assert.IsFalse(rules.ShouldTrack("deep/nested/cache.tmp"));
		}

		[Test]
		public void Glob_DoubleStar_CrossesDirectories()
		{
			Assert.IsTrue(TrackingRules.GlobMatches("**/*.tmp", "deep/nested/cache.tmp"));
			Assert.IsFalse(TrackingRules.GlobMatches("*/*.tmp", "deep/nested/cache.tmp"));
		}

		[Test]
		public void Glob_QuestionMark_MatchesSingleCharacter()
		{
			Assert.IsTrue(TrackingRules.GlobMatches("?.txt", "a.txt"));
			Assert.IsFalse(TrackingRules.GlobMatches("?.txt", "ab.txt"));
		}
	}

	/// <summary>
	/// Metadata store persistence tests (ports AssetMetadataStoreTests) plus
	/// escape round-trips, tamper rejection, and recursive load.
	/// </summary>
	[TestFixture]
	public class AssetMetadataStoreTests
	{
		private string tempDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3meta_" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		[Test]
		public void SaveLoad_RoundTrips()
		{
			var store = new AssetMetadataStore();

			string file = Path.Combine(tempDir, "hero.fbx");

			File.WriteAllText(file, "data");

			var original = new AssetMetadata(
				Guid.NewGuid(),
				"abc123",
				"characters",
				"/hero.fbx",
				true);

			store.Save(file, original);

			Assert.IsTrue(store.TryLoad(file, out AssetMetadata loaded));

			Assert.AreEqual(original, loaded);
		}

		[Test]
		public void SaveLoad_RoundTrips_SpecialCharacters()
		{
			var store = new AssetMetadataStore();

			string file = Path.Combine(tempDir, "hero.fbx");

			File.WriteAllText(file, "data");

			var original = new AssetMetadata(
				Guid.NewGuid(),
				"h",
				"vfs \"quoted\" \\ backslash \n newline \t tab",
				"/path with spaces/and \"quotes\"",
				false);

			store.Save(file, original);

			Assert.IsTrue(store.TryLoad(file, out AssetMetadata loaded));

			Assert.AreEqual(original, loaded);
		}

		[Test]
		public void TryLoad_ReturnsFalse_WhenNoMetaFile()
		{
			var store = new AssetMetadataStore();

			string file = Path.Combine(tempDir, "nope.fbx");

			Assert.IsFalse(store.TryLoad(file, out _));
		}

		[Test]
		public void TryLoad_Throws_OnMalformedJson()
		{
			var store = new AssetMetadataStore();

			string file = Path.Combine(tempDir, "x.fbx");

			File.WriteAllText(file, "data");
			File.WriteAllText(file + AssetMetadataStore.MetaExtension, "{ not json");

			Assert.Throws<TrackingMetadataFormatException>(() => store.TryLoad(file, out _));
		}

		[Test]
		public void TryLoad_Throws_OnMissingMember()
		{
			var store = new AssetMetadataStore();

			string file = Path.Combine(tempDir, "x.fbx");

			File.WriteAllText(file, "data");
			File.WriteAllText(
				file + AssetMetadataStore.MetaExtension,
				"{\"guid\":\"" + Guid.NewGuid().ToString("N") + "\"}");

			Assert.Throws<TrackingMetadataFormatException>(() => store.TryLoad(file, out _));
		}

		[Test]
		public void Delete_RemovesMetaFile()
		{
			var store = new AssetMetadataStore();

			string file = Path.Combine(tempDir, "x.fbx");

			File.WriteAllText(file, "data");

			store.Save(file, new AssetMetadata(Guid.NewGuid(), "h", "default", "/x.fbx", false));

			Assert.IsTrue(store.Delete(file));
			Assert.IsFalse(File.Exists(file + AssetMetadataStore.MetaExtension));
		}

		[Test]
		public void LoadAll_Recurses_AndSkipsNestedTrackerRoots()
		{
			var store = new AssetMetadataStore();

			string f1 = Path.Combine(tempDir, "a.fbx");
			string f2 = Path.Combine(tempDir, "b.fbx");

			File.WriteAllText(f1, "a");
			File.WriteAllText(f2, "b");

			store.Save(f1, new AssetMetadata(Guid.NewGuid(), "h1", "default", "/a.fbx", false));
			store.Save(f2, new AssetMetadata(Guid.NewGuid(), "h2", "default", "/b.fbx", false));

			string nested = Path.Combine(tempDir, "nested");

			Directory.CreateDirectory(nested);

			string f3 = Path.Combine(nested, "c.fbx");

			File.WriteAllText(f3, "c");

			store.Save(f3, new AssetMetadata(Guid.NewGuid(), "h3", "default", "/nested/c.fbx", false));

			IReadOnlyList<KeyValuePair<string, AssetMetadata>> all = store.LoadAll(tempDir);

			Assert.AreEqual(3, all.Count);

			// With a nested tracker root marker, the nested file is excluded.
			File.WriteAllText(Path.Combine(nested, AssetTracker.MarkerFileName), string.Empty);

			all = store.LoadAll(tempDir);

			Assert.AreEqual(2, all.Count);
		}

		[Test]
		public void Save_WritesDeterministicBytes()
		{
			var store = new AssetMetadataStore();

			var metadata = new AssetMetadata(
				new Guid("00112233-4455-6677-8899-aabbccddeeff"),
				"deadbeef",
				"characters",
				"/hero.fbx",
				true);

			string fileA = Path.Combine(tempDir, "a.fbx");
			string fileB = Path.Combine(tempDir, "b.fbx");

			File.WriteAllText(fileA, "a");
			File.WriteAllText(fileB, "b");

			store.Save(fileA, metadata);
			store.Save(fileB, metadata);

			byte[] bytesA = File.ReadAllBytes(fileA + AssetMetadataStore.MetaExtension);
			byte[] bytesB = File.ReadAllBytes(fileB + AssetMetadataStore.MetaExtension);

			CollectionAssert.AreEqual(bytesA, bytesB);
		}
	}
}
