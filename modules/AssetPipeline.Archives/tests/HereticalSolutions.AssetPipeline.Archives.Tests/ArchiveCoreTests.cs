using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Archives.Tests
{
	/// <summary>
	/// Archive core tests: round-trip, determinism, version rejection,
	/// checksum corruption detection, manifest validation.
	/// </summary>
	[TestFixture]
	public class ArchiveCoreTests
	{
		[Test]
		public void RoundTrip_SaveLoad_PreservesAllEntries()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(1);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(2);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(5000, 11);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(42, 22);

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.AddEntry(guidA, "asset-a", "RawBytes", "VFSLink", "folder/asset-a.bin", payloadA);
				writer.AddEntry(guidB, "asset-b", "RawBytes", "VFSLink", "asset-b.bin", payloadB);

				writer.AddChainlink("asset-a", new[]
				{
					new ChainlinkVariant(0, guidA),
					new ChainlinkVariant(10, guidB),
				});

				writer.AddDependencyEdge(guidA, new[] { guidB });
			});

			try
			{
				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					Assert.AreEqual("test-archive", archive.Info.Name);
					Assert.AreEqual(ArchiveFormat.CurrentVersion, archive.Info.FormatVersion);
					Assert.AreEqual(2, archive.Info.EntryCount);
					Assert.AreEqual(2, archive.Manifest.Entries.Count);

					// Entries are stored sorted by path (ordinal).
					Assert.AreEqual("asset-b.bin", archive.Manifest.Entries[0].Path);
					Assert.AreEqual("folder/asset-a.bin", archive.Manifest.Entries[1].Path);

					// Path lookup.
					byte[] readA;
					Assert.IsTrue(archive.TryReadAllBytes("folder/asset-a.bin", out readA));
					CollectionAssert.AreEqual(payloadA, readA);

					// Guid lookup.
					byte[] readB;
					Assert.IsTrue(archive.TryReadAllBytes(guidB, out readB));
					CollectionAssert.AreEqual(payloadB, readB);

					// Entry metadata survives.
					ArchiveEntry entry;
					Assert.IsTrue(archive.TryGetEntry(guidA, out entry));
					Assert.AreEqual("asset-a", entry.Name);
					Assert.AreEqual("RawBytes", entry.TypeTag);
					Assert.AreEqual("VFSLink", entry.LinkKind);
					Assert.AreEqual(payloadA.Length, entry.RawLength);
					Assert.AreEqual(XxHash64.Compute(payloadA), entry.ContentHash);

					// Chainlink survives.
					Assert.AreEqual(1, archive.Manifest.Chainlinks.Count);
					Assert.AreEqual("asset-a", archive.Manifest.Chainlinks[0].Name);
					Assert.AreEqual(2, archive.Manifest.Chainlinks[0].Variants.Length);
					Assert.AreEqual(0, archive.Manifest.Chainlinks[0].Variants[0].Priority);

					// Dependency edge survives.
					Assert.AreEqual(1, archive.Manifest.Dependencies.Count);
					Assert.AreEqual(guidA, archive.Manifest.Dependencies[0].From);
					CollectionAssert.AreEqual(new[] { guidB }, archive.Manifest.Dependencies[0].Dependencies);

					// Missing entries report false, not throw.
					Stream missing;
					Assert.IsFalse(archive.TryOpenRead("nope.bin", out missing));
					Assert.IsNull(missing);
				}
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void Determinism_TwoWrites_ProduceIdenticalBytes()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(3);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(4);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(7777, 33);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(100000, 44);

			// Note: entries added in deliberately different order — the writer
			// sorts by path, so output must still be identical.
			byte[] first = ArchiveTestHelpers.BakeToBytes(writer =>
			{
				writer.AddEntry(guidA, "a", "Raw", "VFSLink", "zeta/last.bin", payloadA);
				writer.AddEntry(guidB, "b", "Raw", "VFSLink", "alpha/first.bin", payloadB);
				writer.AddChainlink("link", new[]
				{
					new ChainlinkVariant(5, guidB),
					new ChainlinkVariant(0, guidA),
				});
				writer.AddDependencyEdge(guidA, new[] { guidB });
			});

			byte[] second = ArchiveTestHelpers.BakeToBytes(writer =>
			{
				writer.AddEntry(guidB, "b", "Raw", "VFSLink", "alpha/first.bin", payloadB);
				writer.AddEntry(guidA, "a", "Raw", "VFSLink", "zeta/last.bin", payloadA);
				writer.AddChainlink("link", new[]
				{
					new ChainlinkVariant(5, guidB),
					new ChainlinkVariant(0, guidA),
				});
				writer.AddDependencyEdge(guidA, new[] { guidB });
			});

			CollectionAssert.AreEqual(first, second);
		}

		[Test]
		public void VersionRejection_FutureVersion_ThrowsTypedException()
		{
			byte[] bytes = ArchiveTestHelpers.BakeToBytes(writer =>
			{
				writer.AddEntry(
					ArchiveTestHelpers.DeterministicGuid(5),
					"a", "Raw", "VFSLink", "a.bin",
					new byte[] { 1, 2, 3 });
			});

			// Version field sits right after the 4-byte magic (little-endian ushort).
			bytes[4] = 0xFF;
			bytes[5] = 0x7F;

			string path = Path.Combine(Path.GetTempPath(), "ap3-test-version-" + Guid.NewGuid().ToString("N") + ".ap3a");
			File.WriteAllBytes(path, bytes);

			try
			{
				Assert.Throws<ArchiveVersionException>(() =>
				{
					using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
					{
					}
				});
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void ChecksumCorruption_FlippedPayloadByte_ThrowsTypedExceptionOnRead()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(6);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(2048, 66);

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.AddEntry(guid, "a", "Raw", "VFSLink", "a.bin", payload);
			});

			try
			{
				long payloadOffset;

				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					ArchiveEntry entry;
					Assert.IsTrue(archive.TryGetEntry(guid, out entry));
					payloadOffset = entry.DataOffset;
				}

				ArchiveTestHelpers.FlipByte(path, payloadOffset + 100);

				using (FileArchive corrupted = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					Stream stream;
					Assert.IsTrue(corrupted.TryOpenRead(guid, out stream));

					using (stream)
					{
						byte[] buffer = new byte[4096];

						Assert.Throws<ArchiveChecksumException>(() =>
						{
							while (stream.Read(buffer, 0, buffer.Length) > 0)
							{
							}
						});
					}
				}
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void ChecksumCorruption_FlippedDirectoryByte_ThrowsTypedExceptionOnOpen()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(7);

			string path = ArchiveTestHelpers.BakeToTempFile(writer =>
			{
				writer.AddEntry(guid, "a", "Raw", "VFSLink", "a.bin", new byte[] { 7 });
			});

			try
			{
				long directoryOffset;

				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					// Directory starts right after the single stored payload
					// (4-byte framing + 1 payload byte for the None codec).
					ArchiveEntry entry;
					Assert.IsTrue(archive.TryGetEntry(guid, out entry));
					directoryOffset = entry.DataOffset + entry.StoredLength;
				}

				ArchiveTestHelpers.FlipByte(path, directoryOffset + 3);

				Assert.Throws<ArchiveChecksumException>(() =>
				{
					using (FileArchive corrupted = new FileArchive(ArchiveLocator.FromFile(path)))
					{
					}
				});
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void Validation_DuplicatePath_RejectedAtFinalize()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(8);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(9);

			Assert.Throws<ArchiveManifestValidationException>(() =>
			{
				ArchiveTestHelpers.BakeToBytes(writer =>
				{
					writer.AddEntry(guidA, "a", "Raw", "VFSLink", "same.bin", new byte[] { 1 });
					writer.AddEntry(guidB, "b", "Raw", "VFSLink", "same.bin", new byte[] { 2 });
				});
			});
		}

		[Test]
		public void Validation_DependencyCycle_RejectedAtFinalize()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(10);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(11);
			Guid guidC = ArchiveTestHelpers.DeterministicGuid(12);

			ArchiveManifestValidationException exception = Assert.Throws<ArchiveManifestValidationException>(() =>
			{
				ArchiveTestHelpers.BakeToBytes(writer =>
				{
					writer.AddEntry(guidA, "a", "Raw", "VFSLink", "a.bin", new byte[] { 1 });
					writer.AddEntry(guidB, "b", "Raw", "VFSLink", "b.bin", new byte[] { 2 });
					writer.AddEntry(guidC, "c", "Raw", "VFSLink", "c.bin", new byte[] { 3 });

					writer.AddDependencyEdge(guidA, new[] { guidB });
					writer.AddDependencyEdge(guidB, new[] { guidC });
					writer.AddDependencyEdge(guidC, new[] { guidA });
				});
			});

			StringAssert.Contains("cycle", exception.Message.ToLowerInvariant());
		}

		[Test]
		public void Validation_MissingChainlinkTarget_RejectedAtFinalize()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(13);
			Guid missing = ArchiveTestHelpers.DeterministicGuid(14);

			Assert.Throws<ArchiveManifestValidationException>(() =>
			{
				ArchiveTestHelpers.BakeToBytes(writer =>
				{
					writer.AddEntry(guidA, "a", "Raw", "VFSLink", "a.bin", new byte[] { 1 });
					writer.AddChainlink("link", new[] { new ChainlinkVariant(0, missing) });
				});
			});
		}

		[Test]
		public void Validation_OrphanDetection_ReportsIsolatedEntries()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(15);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(16);
			Guid orphan = ArchiveTestHelpers.DeterministicGuid(17);

			ArchiveWriter writer = new ArchiveWriter();

			writer.AddEntry(guidA, "a", "Raw", "VFSLink", "a.bin", new byte[] { 1 });
			writer.AddEntry(guidB, "b", "Raw", "VFSLink", "b.bin", new byte[] { 2 });
			writer.AddEntry(orphan, "orphan", "Raw", "VFSLink", "orphan.bin", new byte[] { 3 });
			writer.AddDependencyEdge(guidA, new[] { guidB });

			// Orphans are informational: finalize succeeds…
			byte[] bytes;

			using (MemoryStream destination = new MemoryStream())
			{
				writer.Finalize(destination, "orphan-test", ArchiveTestHelpers.FixedCreatedUtcTicks);
				bytes = destination.ToArray();
			}

			// …but the validator reports them for bake audits.
			using (MemoryStream source = new MemoryStream(bytes, false))
			{
				// Rebuild the manifest through the file archive to validate it.
				string path = Path.Combine(Path.GetTempPath(), "ap3-test-orphan-" + Guid.NewGuid().ToString("N") + ".ap3a");
				File.WriteAllBytes(path, bytes);

				try
				{
					using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
					{
						var errors = ArchiveManifestValidator.Validate(archive.Manifest);

						bool orphanReported = false;

						for (int i = 0; i < errors.Count; i++)
						{
							if (errors[i].StartsWith("Orphan:", StringComparison.Ordinal)
								&& errors[i].Contains("orphan.bin"))
							{
								orphanReported = true;
							}
						}

						Assert.IsTrue(orphanReported, "Orphan entry was not reported by the validator.");
					}
				}
				finally
				{
					File.Delete(path);
				}
			}
		}
	}
}
