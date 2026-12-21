using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Remote;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Direct ranged-read source tests: reads over HTTP range requests
	/// must return the same bytes as <c>FileArchive</c> over the same archive,
	/// lazily (no whole-body download). Loopback integration; skips gracefully
	/// when <c>HttpListener</c> is unavailable.
	/// </summary>
	[TestFixture]
	public class RemoteRangedArchiveSourceTests
	{
		private string _tempRoot;

		[SetUp]
		public void SetUp()
		{
			_tempRoot = Path.Combine(
				Path.GetTempPath(),
				"ap3-ranged-tests-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(_tempRoot);
		}

		[TearDown]
		public void TearDown()
		{
			try
			{
				if (Directory.Exists(_tempRoot))
					Directory.Delete(_tempRoot, true);
			}
			catch
			{
				// Best-effort cleanup.
			}
		}

		[Test]
		public void RangedRead_MatchesFileArchiveByteForByte()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(2001);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(2002);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(200 * 1024, 303); // multi-block
			byte[] payloadB = ArchiveTestHelpers.CompressibleBytes(4096, 0x5A);

			byte[] archiveBytes = ArchiveTestHelpers.BakeToBytes(writer =>
			{
				writer.AddEntry(guidA, "big", "RawBytes", "VFSLink", "data/big.bin", payloadA);
				writer.AddEntry(guidB, "small", "RawBytes", "VFSLink", "small.bin", payloadB);
			});

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string filePath = Path.Combine(_tempRoot, "reference.ap3a");

				File.WriteAllBytes(filePath, archiveBytes);

				var rangedSource = new RemoteRangedArchiveSource();

				using (var reference = new FileArchive(ArchiveLocator.FromFile(filePath)))
				using (IAssetArchive remote = rangedSource.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Assert.AreEqual(reference.Info.Name, remote.Info.Name);
					Assert.AreEqual(reference.Info.EntryCount, remote.Info.EntryCount);
					Assert.AreEqual(reference.Manifest.Entries.Count, remote.Manifest.Entries.Count);

					// Path + guid lookups.
					ArchiveEntry entry;
					Assert.IsTrue(remote.TryGetEntry("data/big.bin", out entry));
					Assert.AreEqual(guidA, entry.Guid);
					Assert.IsTrue(remote.TryGetEntry(guidB, out entry));
					Assert.AreEqual("small.bin", entry.Path);

					// Full payload equality.
					byte[] expectedA;
					byte[] actualA;
					Assert.IsTrue(reference.TryReadAllBytes("data/big.bin", out expectedA));
					Assert.IsTrue(remote.TryReadAllBytes("data/big.bin", out actualA));
					CollectionAssert.AreEqual(expectedA, actualA);

					byte[] expectedB;
					byte[] actualB;
					Assert.IsTrue(reference.TryReadAllBytes(guidB, out expectedB));
					Assert.IsTrue(remote.TryReadAllBytes(guidB, out actualB));
					CollectionAssert.AreEqual(expectedB, actualB);

					// Same small ranged window read from both: identical bytes.
					using (Stream referenceStream = OpenChecked(reference, "data/big.bin"))
					using (Stream remoteStream = OpenChecked(remote, "data/big.bin"))
					{
						byte[] window = new byte[1000];

						referenceStream.Seek(12345, SeekOrigin.Begin);
						remoteStream.Seek(12345, SeekOrigin.Begin);

						int readReference = ReadFully(referenceStream, window, 0, 1000);

						byte[] remoteWindow = new byte[1000];

						int readRemote = ReadFully(remoteStream, remoteWindow, 0, 1000);

						Assert.AreEqual(readReference, readRemote);
						CollectionAssert.AreEqual(window, remoteWindow);
					}
				}

				// Laziness: only ranged traffic, never a whole-body download.
				// (Payload-level laziness — reading the directory does not pull
				// payloads — is asserted in the MissingEntry test, where the
				// payload dominates the archive size.)
				Assert.AreEqual(0, server.FullGetCount, "Ranged source performed a full download.");
				Assert.Greater(server.RangedGetCount, 0);
			}
		}

		[Test]
		public void RangedRead_MissingEntry_ReturnsFalse()
		{
			byte[] archiveBytes = ArchiveTestHelpers.BakeToBytes(writer =>
			{
				writer.AddEntry(
					ArchiveTestHelpers.DeterministicGuid(2003),
					"a", "RawBytes", "VFSLink", "a.bin",
					ArchiveTestHelpers.DeterministicBytes(64 * 1024, 404));
			});

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				var rangedSource = new RemoteRangedArchiveSource();

				using (IAssetArchive remote = rangedSource.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Stream stream;
					Assert.IsFalse(remote.TryOpenRead("nope.bin", out stream));
					Assert.IsNull(stream);

					byte[] bytes;
					Assert.IsFalse(remote.TryReadAllBytes("nope.bin", out bytes));
					Assert.IsNull(bytes);
				}

				// Laziness: opening + manifest lookups fetched only the header and
				// directory — far less than the 64 KiB payload archive.
				Assert.AreEqual(0, server.FullGetCount);
				Assert.Less(
					server.BytesServedViaRanges,
					archiveBytes.Length / 2,
					"Opening pulled more than half the archive — directory-eager/payload-lazy violated.");
			}
		}

		[Test]
		public void RangedRead_Source_RejectsFileLocator()
		{
			var rangedSource = new RemoteRangedArchiveSource();

			Assert.Throws<ArgumentException>(
				() => rangedSource.Open(ArchiveLocator.FromFile("/tmp/nope.ap3")));
		}

		private static Stream OpenChecked(IAssetArchive archive, string path)
		{
			Stream stream;

			Assert.IsTrue(archive.TryOpenRead(path, out stream));

			return stream;
		}

		private static int ReadFully(Stream stream, byte[] buffer, int offset, int count)
		{
			int total = 0;

			while (total < count)
			{
				int read = stream.Read(buffer, offset + total, count - total);

				if (read <= 0)
					break;

				total += read;
			}

			return total;
		}
	}
}
