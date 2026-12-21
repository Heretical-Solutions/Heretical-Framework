using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace HereticalSolutions.FileTracking.Tests
{
	[TestFixture]
	public class FileMetadataTests
	{
		private const string KnownSha256OfAbc =
			"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

		private string tempDirectory;

		[SetUp]
		public void SetUp()
		{
			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"heretical-filetracking-tests",
				Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDirectory);
		}

		[TearDown]
		public void TearDown()
		{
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

		[Test]
		public void ComputeFileHash_KnownContent_ReturnsLowerSha256Hex()
		{
			var path = WriteFile("known.txt", "abc");

			Assert.That(
				FileMetadata.ComputeFileHash(path),
				Is.EqualTo(KnownSha256OfAbc));
		}

		[Test]
		public void ComputeFileHash_MissingFile_ReturnsNull()
		{
			var path = Path.Combine(tempDirectory, "missing.txt");

			Assert.That(FileMetadata.ComputeFileHash(path), Is.Null);
		}

		[Test]
		public void ComputeFileHash_Output_Is64CharLowercaseHexWithoutDashes()
		{
			var path = WriteFile("hashed.txt", "some content");

			var hash = FileMetadata.ComputeFileHash(path);

			Assert.That(Regex.IsMatch(hash, "^[0-9a-f]{64}$"), Is.True);
			Assert.That(hash, Is.EqualTo(hash.ToLowerInvariant()));
		}

		[Test]
		public void SaveThenLoad_RoundTripsAllFields()
		{
			var metadata = new FileMetadata
			{
				FilePath = "/some/dir/file.txt",
				FileHash = KnownSha256OfAbc,
				LastModified = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc),
				FileSize = 1234,
			};
			metadata.CustomData["templateHash"] = "e5f6g7h8";

			var metadataPath = Path.Combine(tempDirectory, "file.txt.gmeta");
			metadata.Save(metadataPath);

			var loaded = FileMetadata.Load(metadataPath);

			Assert.That(loaded, Is.Not.Null);
			Assert.That(loaded.FilePath, Is.EqualTo("/some/dir/file.txt"));
			Assert.That(loaded.FileHash, Is.EqualTo(KnownSha256OfAbc));
			Assert.That(loaded.LastModified.Year, Is.EqualTo(2026));
			Assert.That(loaded.LastModified.Month, Is.EqualTo(12));
			Assert.That(loaded.LastModified.Day, Is.EqualTo(17));
			Assert.That(loaded.LastModified.Hour, Is.EqualTo(10));
			Assert.That(loaded.FileSize, Is.EqualTo(1234));
			Assert.That(
				loaded.CustomData["templateHash"].ToString(),
				Is.EqualTo("e5f6g7h8"));
		}

		[Test]
		public void Save_WritesUtcIso8601Timestamp()
		{
			var metadata = new FileMetadata
			{
				FilePath = "file.txt",
				LastModified = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc),
			};

			var metadataPath = Path.Combine(tempDirectory, "file.txt.gmeta");
			metadata.Save(metadataPath);

			StringAssert.Contains(
				"2026-12-17T10:00:00Z",
				File.ReadAllText(metadataPath));
		}

		[Test]
		public void Load_MissingFile_ReturnsNull()
		{
			var path = Path.Combine(tempDirectory, "missing.txt.gmeta");

			Assert.That(FileMetadata.Load(path), Is.Null);
		}

		[Test]
		public void Load_CorruptJson_ReturnsNull()
		{
			var path = Path.Combine(tempDirectory, "corrupt.txt.gmeta");
			File.WriteAllText(path, "{ not json at all");

			Assert.That(FileMetadata.Load(path), Is.Null);
		}

		[Test]
		public void Load_JsonWithJsonPropertyNames_PopulatesFields()
		{
			var path = Path.Combine(tempDirectory, "wire.txt.gmeta");
			File.WriteAllText(
				path,
				"{\"filePath\":\"a.txt\",\"fileHash\":\"h\",\"lastModified\":\"2026-01-02T03:04:05Z\",\"fileSize\":42,\"customData\":{\"k\":\"v\"}}");

			var loaded = FileMetadata.Load(path);

			Assert.That(loaded, Is.Not.Null);
			Assert.That(loaded.FilePath, Is.EqualTo("a.txt"));
			Assert.That(loaded.FileHash, Is.EqualTo("h"));
			Assert.That(loaded.LastModified.Year, Is.EqualTo(2026));
			Assert.That(loaded.LastModified.Month, Is.EqualTo(1));
			Assert.That(loaded.LastModified.Day, Is.EqualTo(2));
			Assert.That(loaded.LastModified.Hour, Is.EqualTo(3));
			Assert.That(loaded.LastModified.Minute, Is.EqualTo(4));
			Assert.That(loaded.FileSize, Is.EqualTo(42));
			Assert.That(loaded.CustomData["k"].ToString(), Is.EqualTo("v"));
		}

		[Test]
		public void CreateFromFile_TracksConfiguredFields()
		{
			var path = WriteFile("tracked.txt", "abc");
			var definition = new MetadataDefinition
			{
				TrackFileHash = true,
				TrackModifiedDate = true,
				TrackFileSize = true,
			};

			var metadata = FileMetadata.CreateFromFile(path, definition);

			Assert.That(metadata, Is.Not.Null);
			Assert.That(metadata.FilePath, Is.EqualTo(path));
			Assert.That(metadata.FileHash, Is.EqualTo(KnownSha256OfAbc));
			Assert.That(metadata.LastModified, Is.Not.EqualTo(default(DateTime)));
			Assert.That(metadata.FileSize, Is.EqualTo(3));
		}

		[Test]
		public void CreateFromFile_SkipsUntrackedFields()
		{
			var path = WriteFile("untracked.txt", "abc");
			var definition = new MetadataDefinition
			{
				TrackFileHash = false,
				TrackModifiedDate = false,
				TrackFileSize = false,
			};

			var metadata = FileMetadata.CreateFromFile(path, definition);

			Assert.That(metadata, Is.Not.Null);
			Assert.That(metadata.FilePath, Is.EqualTo(path));
			Assert.That(metadata.FileHash, Is.Null);
			Assert.That(metadata.LastModified, Is.EqualTo(default(DateTime)));
			Assert.That(metadata.FileSize, Is.EqualTo(0));
		}

		[Test]
		public void CreateFromFile_MissingFile_ReturnsNull()
		{
			var path = Path.Combine(tempDirectory, "missing.txt");

			Assert.That(
				FileMetadata.CreateFromFile(path, new MetadataDefinition()),
				Is.Null);
		}

		[Test]
		public void CreateFromFile_MergesCustomFields()
		{
			var path = WriteFile("custom.txt", "x");
			var definition = new MetadataDefinition();
			definition.CustomFields["generatedBy"] = "FileTrackingTests";

			var metadata = FileMetadata.CreateFromFile(path, definition);

			Assert.That(metadata.CustomData["generatedBy"], Is.EqualTo("FileTrackingTests"));
		}
	}
}