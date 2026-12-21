using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Archives.Tests
{
	/// <summary>
	/// In-memory archive (test double) tests and xxHash64 reference vectors.
	/// </summary>
	[TestFixture]
	public class InMemoryArchiveTests
	{
		[Test]
		public void InMemoryArchive_RoundTrip()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(201);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(202);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(1024, 555);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(128, 666);

			ArchiveEntry[] entries =
			{
				new ArchiveEntry(guidA, "a", "Raw", "VFSLink", "a.bin", 0, payloadA.Length, payloadA.Length, XxHash64.Compute(payloadA), ArchiveCodecId.None),
				new ArchiveEntry(guidB, "b", "Raw", "VFSLink", "b.bin", 0, payloadB.Length, payloadB.Length, XxHash64.Compute(payloadB), ArchiveCodecId.None),
			};

			ArchiveManifest manifest = new ArchiveManifest(
				entries,
				new[] { new ChainlinkRecord("a", new[] { new ChainlinkVariant(0, guidA) }) },
				new[] { new DependencyEdge(guidA, new[] { guidB }) });

			Dictionary<Guid, byte[]> payloads = new Dictionary<Guid, byte[]>
			{
				{ guidA, payloadA },
				{ guidB, payloadB },
			};

			ArchiveInfo info = new ArchiveInfo(
				"memory",
				ArchiveFormat.CurrentVersion,
				ArchiveCodecId.None,
				ArchiveFormat.DefaultBlockSize,
				ArchiveTestHelpers.FixedCreatedUtcTicks,
				1234UL,
				entries.Length);

			using (InMemoryArchive archive = new InMemoryArchive(info, manifest, payloads))
			{
				Assert.AreEqual("memory", archive.Info.Name);
				Assert.AreEqual(2, archive.Manifest.Entries.Count);

				byte[] readA;
				Assert.IsTrue(archive.TryReadAllBytes("a.bin", out readA));
				CollectionAssert.AreEqual(payloadA, readA);

				byte[] readB;
				Assert.IsTrue(archive.TryReadAllBytes(guidB, out readB));
				CollectionAssert.AreEqual(payloadB, readB);

				Stream missing;
				Assert.IsFalse(archive.TryOpenRead("missing.bin", out missing));
			}
		}

		[Test]
		public void InMemoryArchive_CorruptedPayload_ThrowsTypedExceptionOnRead()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(203);

			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 777);

			// Manifest records the hash of a *different* content — simulating corruption.
			byte[] tampered = (byte[])payload.Clone();
			tampered[10] ^= 0xFF;

			ArchiveEntry[] entries =
			{
				new ArchiveEntry(guid, "a", "Raw", "VFSLink", "a.bin", 0, payload.Length, payload.Length, XxHash64.Compute(payload), ArchiveCodecId.None),
			};

			ArchiveManifest manifest = new ArchiveManifest(
				entries,
				new ChainlinkRecord[0],
				new DependencyEdge[0]);

			ArchiveInfo info = new ArchiveInfo(
				"memory",
				ArchiveFormat.CurrentVersion,
				ArchiveCodecId.None,
				ArchiveFormat.DefaultBlockSize,
				ArchiveTestHelpers.FixedCreatedUtcTicks,
				0UL,
				1);

			using (InMemoryArchive archive = new InMemoryArchive(
				info,
				manifest,
				new Dictionary<Guid, byte[]> { { guid, tampered } }))
			{
				Stream stream;
				Assert.IsTrue(archive.TryOpenRead(guid, out stream));

				using (stream)
				{
					byte[] buffer = new byte[512];

					Assert.Throws<ArchiveChecksumException>(() =>
					{
						while (stream.Read(buffer, 0, buffer.Length) > 0)
						{
						}
					});
				}
			}
		}

		[Test]
		public void XxHash64_MatchesReferenceVectors()
		{
			// Reference vectors of the xxHash64 algorithm (seed 0), e.g. as produced
			// by the reference implementation and K4os.Hash.xxHash.
			AssertHash(0xEF46DB3751D8E999UL, new byte[0]);
			AssertHash(0x089471A1194BE96AUL, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33 });

			byte[] lorem = System.Text.Encoding.ASCII.GetBytes("The quick brown fox jumps over the lazy dog");
			AssertHash(0x0B242D361FDA71BCUL, lorem);
		}

		[Test]
		public void XxHash64_StreamingEqualsOneShot()
		{
			byte[] data = ArchiveTestHelpers.DeterministicBytes(100_003, 888);

			ulong oneShot = XxHash64.Compute(data);

			// Streamed in awkward chunk sizes crossing the 32-byte stripe boundary.
			XxHash64 streaming = XxHash64.Create();

			int offset = 0;
			int[] chunks = { 1, 7, 31, 32, 33, 100, 4096 };

			int chunkIndex = 0;

			while (offset < data.Length)
			{
				int step = Math.Min(chunks[chunkIndex % chunks.Length], data.Length - offset);

				streaming.Update(data, offset, step);

				offset += step;
				chunkIndex++;
			}

			Assert.AreEqual(oneShot, streaming.FinalizeHash());
		}

		private static void AssertHash(ulong expected, byte[] data)
		{
			Assert.AreEqual(
				expected,
				XxHash64.Compute(data),
				"xxHash64 mismatch for " + data.Length + " bytes.");

			// Also through the streaming API in two halves.
			XxHash64 streaming = XxHash64.Create();

			int half = data.Length / 2;

			if (half > 0)
				streaming.Update(data, 0, half);

			streaming.Update(data, half, data.Length - half);

			Assert.AreEqual(expected, streaming.FinalizeHash(), "Streaming xxHash64 mismatch.");
		}
	}
}
