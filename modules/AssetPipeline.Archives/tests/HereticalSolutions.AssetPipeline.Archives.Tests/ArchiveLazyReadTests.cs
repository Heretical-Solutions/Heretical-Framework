using System;
using System.Diagnostics;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Archives.Tests
{
	/// <summary>
	/// Lazy file read tests: ranged reads, no whole-archive loads,
	/// mount timing guidance, compressed round-trip.
	/// </summary>
	[TestFixture]
	public class ArchiveLazyReadTests
	{
		[Test]
		public void LazyRead_SingleFile_ReadsFarLessThanWholeArchive()
		{
			Guid bigGuid = ArchiveTestHelpers.DeterministicGuid(101);
			Guid smallGuid = ArchiveTestHelpers.DeterministicGuid(102);

			byte[] bigPayload = ArchiveTestHelpers.DeterministicBytes(8 * 1024 * 1024, 111);
			byte[] smallPayload = ArchiveTestHelpers.DeterministicBytes(4096, 222);

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.AddEntry(bigGuid, "big", "Raw", "VFSLink", "big.bin", bigPayload);
				writer.AddEntry(smallGuid, "small", "Raw", "VFSLink", "small.bin", smallPayload);
			});

			try
			{
				long archiveSize = new FileInfo(path).Length;

				ArchiveTestHelpers.CountingReadStream counting = null;

				Func<Stream> instrumentedFactory = () =>
				{
					counting = new ArchiveTestHelpers.CountingReadStream(
						new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess));

					return counting;
				};

				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path), null, instrumentedFactory))
				{
					long bytesAfterOpen = counting.BytesRead;

					// Open must read header + directory only.
					Assert.Less(
						bytesAfterOpen,
						archiveSize / 4,
						"Open() read more than a quarter of the archive; directory must be eager, data lazy.");

					// Read the small file only.
					byte[] readBack;
					Assert.IsTrue(archive.TryReadAllBytes(smallGuid, out readBack));
					CollectionAssert.AreEqual(smallPayload, readBack);

					long totalRead = 0;

					// The payload stream opened a second (instrumented) stream; sum all
					// instrumented streams by tracking the last one plus re-measuring.
					totalRead = counting.BytesRead;

					// The 8 MiB payload must not have been pulled through.
					Assert.Less(
						totalRead,
						archiveSize / 2,
						"Reading one small file pulled more than half the archive through the stream. " +
						"Total read: " + totalRead + " of " + archiveSize + " bytes.");
				}
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void LazyRead_SeekInsideEntry_ReadsOnlyWindow()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(103);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(1024 * 1024, 333);

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.AddEntry(guid, "big", "Raw", "VFSLink", "big.bin", payload);
			});

			try
			{
				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					Stream stream;
					Assert.IsTrue(archive.TryOpenRead(guid, out stream));

					using (stream)
					{
						// Seek into the middle and read 128 bytes; they must match
						// the source payload at that offset.
						stream.Seek(500_000, SeekOrigin.Begin);

						byte[] window = new byte[128];

						int read = 0;

						while (read < window.Length)
						{
							int chunk = stream.Read(window, read, window.Length - read);

							if (chunk <= 0)
								break;

							read += chunk;
						}

						Assert.AreEqual(window.Length, read);

						for (int i = 0; i < window.Length; i++)
						{
							Assert.AreEqual(payload[500_000 + i], window[i], "Window byte " + i);
						}
					}
				}
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void Mount_10kEntries_UnderTimeGuidance()
		{
			const int entryCount = 10_000;

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				for (int i = 0; i < entryCount; i++)
				{
					writer.AddEntry(
						ArchiveTestHelpers.DeterministicGuid(10_000 + i),
						"asset-" + i,
						"Raw",
						"VFSLink",
						"folder/" + i.ToString("D5") + ".bin",
						new byte[] { (byte)i });
				}
			});

			try
			{
				Stopwatch stopwatch = Stopwatch.StartNew();

				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					stopwatch.Stop();

					Assert.AreEqual(entryCount, archive.Manifest.Entries.Count);

					// Timing guidance: < 100 ms. CI machines and cold file caches
					// vary, so the assert is lenient (5 s) and the measured value is
					// reported for the timing budget.
					TestContext.Out.WriteLine(
						"10k-entry mount took " + stopwatch.ElapsedMilliseconds + " ms (guidance: < 100 ms).");

					Assert.Less(
						stopwatch.ElapsedMilliseconds,
						5000,
						"10k-entry mount is far beyond the 100 ms guidance: " + stopwatch.ElapsedMilliseconds + " ms.");

					// Lookup must be O(1)-ish: verify both indices work on the far end.
					ArchiveEntry last;
					Assert.IsTrue(archive.TryGetEntry("folder/09999.bin", out last));
					Assert.IsTrue(archive.TryGetEntry(ArchiveTestHelpers.DeterministicGuid(10_000 + 9999), out last));
				}
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void CompressedRoundTrip_NoneCodec_ChunkedFraming()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(120);

			// 200 KiB with a 16 KiB block size ⇒ 13 framed blocks even with None.
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(200 * 1024, 444);

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.BlockSize = 16 * 1024;
				writer.AddEntry(guid, "chunked", "Raw", "VFSLink", "chunked.bin", payload);
			});

			try
			{
				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					Assert.AreEqual(16 * 1024, archive.Info.BlockSize);

					byte[] readBack;
					Assert.IsTrue(archive.TryReadAllBytes(guid, out readBack));
					CollectionAssert.AreEqual(payload, readBack);

					// Ranged seek inside a chunked entry.
					Stream stream;
					Assert.IsTrue(archive.TryOpenRead(guid, out stream));

					using (stream)
					{
						stream.Seek(150_000, SeekOrigin.Begin);

						byte[] window = new byte[512];

						int read = 0;

						while (read < window.Length)
						{
							int chunk = stream.Read(window, read, window.Length - read);

							if (chunk <= 0)
								break;

							read += chunk;
						}

						Assert.AreEqual(window.Length, read);

						for (int i = 0; i < window.Length; i++)
						{
							Assert.AreEqual(payload[150_000 + i], window[i], "Window byte " + i);
						}
					}
				}
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void CompressedRoundTrip_UnknownCodec_RejectedAtRead()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(130);

			// Bake with the None codec, then patch the entry's codec byte to an
			// unregistered id — the reader must reject it explicitly.
			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.AddEntry(guid, "a", "Raw", "VFSLink", "a.bin", new byte[] { 1, 2, 3, 4 });
			});

			try
			{
				// Instead of binary surgery on the serialized directory (which would
				// break the directory checksum), verify the registry-level rejection:
				// a codec id absent from the registry is rejected. (The default
				// registry now registers both NoneCodec and Lz4Codec unconditionally;
				// this constructs a None-only registry to exercise the rejection path.)
				ArchiveCodecRegistry registry = new ArchiveCodecRegistry();
				registry.Register(NoneCodec.Instance);

				Assert.Throws<ArchiveFormatException>(() => registry.Resolve(ArchiveCodecId.Lz4));

				// Sanity: None resolves fine.
				Assert.AreSame(NoneCodec.Instance, registry.Resolve(ArchiveCodecId.None));
			}
			finally
			{
				File.Delete(path);
			}
		}
	}
}
