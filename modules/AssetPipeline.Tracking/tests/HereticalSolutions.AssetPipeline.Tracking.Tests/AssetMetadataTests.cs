using System;

using HereticalSolutions.AssetPipeline.Tracking;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Tracking.Tests
{
	/// <summary>
	/// Immutable-metadata characterization: constructor coalescing, the With*
	/// copy methods, the equality/hash-code contract, and the ToString shape.
	/// </summary>
	[TestFixture]
	public class AssetMetadataTests
	{
		[Test]
		public void Constructor_NullVfsPath_FallsBackToDefault()
		{
			AssetMetadata metadata = new AssetMetadata(Guid.NewGuid(), "h", null, "/x.txt", false);

			Assert.AreEqual(AssetMetadata.DefaultVfsPath, metadata.VfsPath);
			Assert.AreEqual("default", metadata.VfsPath);
		}

		[Test]
		public void Constructor_NullStrings_CoalesceToEmpty()
		{
			AssetMetadata metadata = new AssetMetadata(Guid.NewGuid(), null, "arch", null, true);

			Assert.AreEqual(string.Empty, metadata.ContentHash);
			Assert.AreEqual(string.Empty, metadata.PathInsideVFS);
			Assert.AreEqual("arch", metadata.VfsPath);
			Assert.IsTrue(metadata.IsVfsPathLocked);
		}

		[Test]
		public void WithMethods_ReturnCopies_KeepOtherFields()
		{
			Guid guid = Guid.NewGuid();

			AssetMetadata original = new AssetMetadata(guid, "hash1", "arch", "/a.txt", true);

			AssetMetadata byHash = original.WithContentHash("hash2");
			AssetMetadata byLocation = original.WithVfsLocation("arch2", "/b.txt");
			AssetMetadata byLock = original.WithVfsPathLocked(false);

			Assert.AreEqual("hash2", byHash.ContentHash);
			Assert.AreEqual(guid, byHash.Guid);
			Assert.AreEqual("arch", byHash.VfsPath);
			Assert.AreEqual("/a.txt", byHash.PathInsideVFS);
			Assert.IsTrue(byHash.IsVfsPathLocked);

			Assert.AreEqual("arch2", byLocation.VfsPath);
			Assert.AreEqual("/b.txt", byLocation.PathInsideVFS);
			Assert.AreEqual("hash1", byLocation.ContentHash);
			Assert.IsTrue(byLocation.IsVfsPathLocked);

			Assert.IsFalse(byLock.IsVfsPathLocked);
			Assert.AreEqual("hash1", byLock.ContentHash);

			// The original is untouched.
			Assert.AreEqual("hash1", original.ContentHash);
			Assert.AreEqual("arch", original.VfsPath);
			Assert.IsTrue(original.IsVfsPathLocked);
		}

		[Test]
		public void Equality_MatchesOnAllFields()
		{
			Guid guid = Guid.NewGuid();

			AssetMetadata a = new AssetMetadata(guid, "h", "arch", "/x.txt", true);
			AssetMetadata b = new AssetMetadata(guid, "h", "arch", "/x.txt", true);
			AssetMetadata differentGuid = new AssetMetadata(Guid.NewGuid(), "h", "arch", "/x.txt", true);
			AssetMetadata differentLock = new AssetMetadata(guid, "h", "arch", "/x.txt", false);

			Assert.AreEqual(a, b);
			Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
			Assert.AreNotEqual(a, differentGuid);
			Assert.AreNotEqual(a, differentLock);
			Assert.IsFalse(a.Equals(null));
			Assert.IsFalse(a.Equals("not metadata"));
		}

		[Test]
		public void ToString_CarriesGuidAndCoordinate()
		{
			AssetMetadata metadata = new AssetMetadata(
				new Guid("00112233-4455-6677-8899-aabbccddeeff"),
				"h",
				"arch",
				"/hero.fbx",
				true);

			StringAssert.Contains("00112233445566778899aabbccddeeff", metadata.ToString());
			StringAssert.Contains("arch:/hero.fbx", metadata.ToString());
		}
	}

	/// <summary>
	/// Event carrier characterization: the ToString shapes and the default
	/// struct. Queue delivery semantics are covered by the lifecycle fixtures.
	/// </summary>
	[TestFixture]
	public class AssetChangeEventTests
	{
		[Test]
		public void ToString_WithoutOldPath_ShowsSinglePath()
		{
			var changeEvent = new AssetChangeEvent(AssetChangeKind.Created, "/a.txt", null, null);

			Assert.AreEqual("Created(/a.txt)", changeEvent.ToString());
		}

		[Test]
		public void ToString_WithOldPath_ShowsTransition()
		{
			var changeEvent = new AssetChangeEvent(AssetChangeKind.Moved, "/b.txt", "/a.txt", null);

			Assert.AreEqual("Moved(/a.txt -> /b.txt)", changeEvent.ToString());
		}

		[Test]
		public void DefaultStruct_IsCreatedWithNullPayloads()
		{
			AssetChangeEvent changeEvent = default(AssetChangeEvent);

			Assert.AreEqual(AssetChangeKind.Created, changeEvent.Kind);
			Assert.IsNull(changeEvent.FilePath);
			Assert.IsNull(changeEvent.OldFilePath);
			Assert.IsNull(changeEvent.Metadata);
		}
	}

	/// <summary>
	/// Exception carrier characterization: message composition, property
	/// carriage, inner-exception retention, and guid-array cloning.
	/// </summary>
	[TestFixture]
	public class TrackingExceptionTests
	{
		[Test]
		public void MetadataFormat_CarriesPathAndReason()
		{
			var exception = new TrackingMetadataFormatException("/tmp/x.assetmeta", "missing member");

			StringAssert.Contains("/tmp/x.assetmeta", exception.Message);
			StringAssert.Contains("missing member", exception.Message);
			Assert.AreEqual("/tmp/x.assetmeta", exception.FilePath);
			Assert.AreEqual("missing member", exception.Reason);
			Assert.IsInstanceOf<TrackingException>(exception);
		}

		[Test]
		public void MetadataFormat_RetainsInnerException()
		{
			FormatException inner = new FormatException("bad json");

			var exception = new TrackingMetadataFormatException("/tmp/x.assetmeta", "invalid JSON", inner);

			Assert.AreSame(inner, exception.InnerException);
		}

		[Test]
		public void DuplicateVfs_ComposesMessageAndCarriesCoordinate()
		{
			Guid first = new Guid("00000000-0000-0000-0000-000000000001");
			Guid second = new Guid("00000000-0000-0000-0000-000000000002");

			var exception = new DuplicateVfsPathException("arch", "/same.txt", new[] { first, second });

			StringAssert.Contains("arch:/same.txt", exception.Message);
			StringAssert.Contains("2 tracked files", exception.Message);
			StringAssert.Contains(first.ToString("N"), exception.Message);
			StringAssert.Contains(second.ToString("N"), exception.Message);
			Assert.AreEqual("arch", exception.VfsPath);
			Assert.AreEqual("/same.txt", exception.PathInsideVFS);
			Assert.AreEqual(2, exception.OffendingGuids.Length);
		}

		[Test]
		public void DuplicateVfs_NullGuids_ClonesToEmptyArray()
		{
			var exception = new DuplicateVfsPathException("arch", "/x.txt", null);

			Assert.AreEqual(0, exception.OffendingGuids.Length);
			StringAssert.Contains("0 tracked files", exception.Message);
		}
	}
}