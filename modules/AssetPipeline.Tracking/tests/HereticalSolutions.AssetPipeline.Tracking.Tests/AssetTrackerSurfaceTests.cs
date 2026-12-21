using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Tracking.Tests
{
	/// <summary>
	/// Additional tracker surface: rule reclassification, disk-fallback
	/// metadata reads, guid-allocator injection, path normalization,
	/// registration lifecycle edges, and the metadata schema-version guard.
	/// </summary>
	[TestFixture]
	public class AssetTrackerSurfaceTests
	{
		private string tempRoot;

		private AssetTracker tracker;

		private List<AssetChangeEvent> drained;

		[SetUp]
		public void SetUp()
		{
			tempRoot = Path.Combine(Path.GetTempPath(), "apsurface_" + Guid.NewGuid().ToString("N"));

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

		private string CreateTrackerRoot(string name = "root")
		{
			string dir = Path.Combine(tempRoot, name);

			Directory.CreateDirectory(dir);

			File.WriteAllText(Path.Combine(dir, AssetTracker.MarkerFileName), string.Empty);

			return dir;
		}

		private void ScanAndDrain()
		{
			drained.Clear();

			tracker.Scan();

			tracker.Events.Drain();
		}

		[Test]
		public void SetRules_UnregisteredRoot_Throws()
		{
			Assert.Throws<TrackingException>(() => tracker.SetRules(tempRoot, new TrackingRules()));
		}

		[Test]
		public void SetRules_ExcludingTrackedFile_DeletesMetadataOnNextScan()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = Path.Combine(dir, "cache.tmp");

			File.WriteAllText(file, "cache");

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.IsTrue(File.Exists(file + AssetMetadataStore.MetaExtension));

			var rules = new TrackingRules();

			rules.Exclude("*.tmp");

			tracker.SetRules(dir, rules);

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Deleted, drained[0].Kind);
			Assert.IsFalse(File.Exists(file + AssetMetadataStore.MetaExtension));
			Assert.IsNull(tracker.GetMetadata(file));
		}

		[Test]
		public void SetRules_ReIncludingExcludedFile_MintsFreshGuid()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = Path.Combine(dir, "cache.tmp");

			File.WriteAllText(file, "cache");

			ScanAndDrain();

			Guid originalGuid = tracker.GetMetadata(file).Guid;

			var excludeTmp = new TrackingRules();

			excludeTmp.Exclude("*.tmp");

			tracker.SetRules(dir, excludeTmp);

			ScanAndDrain();

			var includeTmp = new TrackingRules();

			includeTmp.Include("*.tmp");

			tracker.SetRules(dir, includeTmp);

			ScanAndDrain();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual(AssetChangeKind.Created, drained[0].Kind);

			Guid newGuid = tracker.GetMetadata(file).Guid;

			Assert.AreNotEqual(originalGuid, newGuid);
		}

		[Test]
		public void GetMetadata_FallsBackToDisk_WhenNotInSnapshot()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = Path.Combine(dir, "hero.fbx");

			File.WriteAllText(file, "mesh");

			ScanAndDrain();

			AssetMetadata inSnapshot = tracker.GetMetadata(file);

			Assert.IsNotNull(inSnapshot);

			tracker.TryUnregisterTrackerRoot(dir);

			// The snapshot is cleared but the .assetmeta stays on disk.
			AssetMetadata fromDisk = tracker.GetMetadata(file);

			Assert.IsNotNull(fromDisk);
			Assert.AreEqual(inSnapshot.Guid, fromDisk.Guid);
			Assert.AreEqual(inSnapshot.ContentHash, fromDisk.ContentHash);
		}

		[Test]
		public void InjectedGuidAllocator_IsUsedForNewFiles()
		{
			Guid fixedGuid = new Guid("11112222-3333-4444-5555-666677778888");

			var allocator = new FixedGuidAllocator(fixedGuid);

			var localTracker = new AssetTracker(guidAllocator: allocator, projectRootPath: tempRoot);

			string dir = CreateTrackerRoot();

			localTracker.TryRegisterTrackerRoot(dir, out _);

			File.WriteAllText(Path.Combine(dir, "hero.fbx"), "mesh");

			localTracker.Scan();

			localTracker.Events.Drain();

			AssetMetadata metadata = localTracker.GetMetadata(Path.Combine(dir, "hero.fbx"));

			Assert.AreEqual(fixedGuid, metadata.Guid);
			Assert.AreEqual(1, allocator.AllocateCount);
		}

		[Test]
		public void NormalizePath_AbsoluteizesForwardSlashesAndTrims()
		{
			string normalized = AssetTracker.NormalizePath(tempRoot + Path.DirectorySeparatorChar);

			Assert.IsFalse(normalized.EndsWith("/"));
			Assert.IsFalse(normalized.Contains("\\"));
			Assert.AreEqual(
				Path.GetFullPath(tempRoot).Replace('\\', '/').TrimEnd('/'),
				normalized);
		}

		[Test]
		public void RegisterTrackerRoot_Twice_ReturnsSameRoot()
		{
			string dir = CreateTrackerRoot();

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(dir, out TrackerRoot first));
			Assert.IsTrue(tracker.TryRegisterTrackerRoot(dir, out TrackerRoot second));

			Assert.AreSame(first, second);
			Assert.AreEqual(1, tracker.TrackerRoots.Count);
		}

		[Test]
		public void UnregisterTrackerRoot_UnknownRoot_ReturnsFalse()
		{
			Assert.IsFalse(tracker.TryUnregisterTrackerRoot(Path.Combine(tempRoot, "missing")));
		}

		[Test]
		public void MetadataStore_RejectsUnsupportedSchemaVersion()
		{
			string dir = CreateTrackerRoot();

			tracker.TryRegisterTrackerRoot(dir, out _);

			string file = Path.Combine(dir, "hero.fbx");

			File.WriteAllText(file, "mesh");

			ScanAndDrain();

			File.WriteAllText(
				file + AssetMetadataStore.MetaExtension,
				"{\"version\":99,\"guid\":\"" + Guid.NewGuid().ToString("N") +
				"\",\"hash\":\"h\",\"vfsPath\":\"default\",\"pathInsideVFS\":\"/hero.fbx\",\"isVfsPathLocked\":false}");

			Assert.Throws<TrackingMetadataFormatException>(
				() => tracker.MetadataStore.TryLoad(file, out _));
		}

		private sealed class FixedGuidAllocator : IGuidAllocator
		{
			private readonly Guid guid;

			public FixedGuidAllocator(Guid guid)
			{
				this.guid = guid;
			}

			public int AllocateCount { get; private set; }

			public Guid Allocate()
			{
				AllocateCount++;

				return guid;
			}
		}
	}
}