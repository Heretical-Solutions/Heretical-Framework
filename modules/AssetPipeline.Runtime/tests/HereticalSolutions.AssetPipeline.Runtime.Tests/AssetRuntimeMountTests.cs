using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Mount/unmount bookkeeping: manifest-driven registration (no guid minting),
	/// name/priority resolution, guid stability across remount, unmount refusal
	/// with named offenders (V2 parity — V2 returned a bare <c>false</c>).
	/// </summary>
	[TestFixture]
	public class AssetRuntimeMountTests
	{
		private AssetRuntime _runtime;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
		}

		[Test]
		public void Mount_Null_ReturnsFalse()
		{
			Assert.IsFalse(_runtime.Mount(null));
		}

		[Test]
		public void Mount_SameArchiveTwice_ReturnsFalse()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(1);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 11);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				Assert.IsTrue(_runtime.Mount(archive));
				Assert.IsFalse(_runtime.Mount(archive));
			}
		}

		[Test]
		public void Mount_RegistersBakedGuids_NoMinting()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(10);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(11);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(64, 12);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(64, 13);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(guidA, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payloadA),
					RuntimeTestHelpers.MakeEntry(guidB, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", payloadB),
				},
				new Dictionary<Guid, byte[]> { { guidA, payloadA }, { guidB, payloadB } }))
			{
				Assert.IsTrue(_runtime.Mount(archive));

				IAssetRecord recordA;
				IAssetRecord recordB;

				Assert.IsTrue(_runtime.TryGet(guidA, out recordA));
				Assert.IsTrue(_runtime.TryGet(guidB, out recordB));

				// Exactly the baked guids — mount never mints.
				Assert.AreEqual(guidA, recordA.Guid);
				Assert.AreEqual(guidB, recordB.Guid);
				Assert.AreEqual("a", recordA.Name);
				Assert.AreEqual("b", recordB.Name);
				Assert.AreEqual(AssetLinkKind.VFSLink, recordA.Link.Kind);
			}
		}

		[Test]
		public void Mount_DuplicateGuidAcrossArchives_Throws()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(20);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(32, 21);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(32, 22);

			using (TestArchive archiveA = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payloadA) },
				new Dictionary<Guid, byte[]> { { guid, payloadA } }))
			using (TestArchive archiveB = RuntimeTestHelpers.MemoryArchive(
				"b",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", payloadB) },
				new Dictionary<Guid, byte[]> { { guid, payloadB } }))
			{
				Assert.IsTrue(_runtime.Mount(archiveA));

				Assert.Throws<AssetMountException>(() => _runtime.Mount(archiveB));
			}
		}

		[Test]
		public void Mount_DanglingDependency_Throws()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(30);
			Guid missing = ArchiveTestHelpers.DeterministicGuid(31);

			byte[] payload = ArchiveTestHelpers.DeterministicBytes(32, 23);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } },
				dependencies: new[] { new DependencyEdge(guid, new[] { missing }) }))
			{
				Assert.Throws<AssetMountException>(() => _runtime.Mount(archive));
			}
		}

		[Test]
		public void Mount_CyclicManifest_Rejected()
		{
			// In-memory archives bypass the writer, so a cyclic manifest reaches
			// the runtime — mount must re-assert the bake-time cycle gate.
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(40);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(41);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(32, 24);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(32, 25);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"cycle",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(guidA, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payloadA),
					RuntimeTestHelpers.MakeEntry(guidB, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", payloadB),
				},
				new Dictionary<Guid, byte[]> { { guidA, payloadA }, { guidB, payloadB } },
				dependencies: new[]
				{
					new DependencyEdge(guidA, new[] { guidB }),
					new DependencyEdge(guidB, new[] { guidA }),
				}))
			{
				AssetMountException exception = Assert.Throws<AssetMountException>(
					() => _runtime.Mount(archive));

				Assert.IsTrue(exception.Message.IndexOf("cycle", StringComparison.OrdinalIgnoreCase) >= 0);

				// Nothing was registered.
				IAssetRecord record;
				Assert.IsFalse(_runtime.TryGet(guidA, out record));
				Assert.IsFalse(_runtime.TryGet(guidB, out record));
			}
		}

		[Test]
		public void Mount_DanglingChainlinkTarget_Throws()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(50);
			Guid missing = ArchiveTestHelpers.DeterministicGuid(51);

			byte[] payload = ArchiveTestHelpers.DeterministicBytes(32, 26);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(0, missing) }) }))
			{
				Assert.Throws<AssetMountException>(() => _runtime.Mount(archive));
			}
		}

		[Test]
		public void TryGet_Missing_ReturnsFalse()
		{
			IAssetRecord record;

			Assert.IsFalse(_runtime.TryGet(ArchiveTestHelpers.DeterministicGuid(60), out record));
			Assert.IsFalse(_runtime.TryGet("nope", out record));
			Assert.IsFalse(_runtime.TryGet((string)null, out record));
		}

		[Test]
		public void TryGet_ByName_SameNameEntries_HighestPriorityWins()
		{
			Guid lowGuid = ArchiveTestHelpers.DeterministicGuid(70);
			Guid highGuid = ArchiveTestHelpers.DeterministicGuid(71);

			byte[] lowPayload = ArchiveTestHelpers.DeterministicBytes(32, 27);
			byte[] highPayload = ArchiveTestHelpers.DeterministicBytes(32, 28);

			using (TestArchive low = RuntimeTestHelpers.MemoryArchive(
				"low",
				new[] { RuntimeTestHelpers.MakeEntry(lowGuid, "hero", "Raw", AssetLinkTags.VFSLink, "low.bin", lowPayload) },
				new Dictionary<Guid, byte[]> { { lowGuid, lowPayload } }))
			using (TestArchive high = RuntimeTestHelpers.MemoryArchive(
				"high",
				new[] { RuntimeTestHelpers.MakeEntry(highGuid, "hero", "Raw", AssetLinkTags.VFSLink, "high.bin", highPayload) },
				new Dictionary<Guid, byte[]> { { highGuid, highPayload } }))
			{
				_runtime.Mount(low, priority: 1);
				_runtime.Mount(high, priority: 10);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet("hero", out record));
				Assert.AreEqual(highGuid, record.Guid);
				Assert.AreEqual(10, record.Priority);
			}
		}

		[Test]
		public void TryGet_ByName_ChainlinkTakesPrecedenceOverPlainEntry()
		{
			Guid plainGuid = ArchiveTestHelpers.DeterministicGuid(80);
			Guid variantGuid = ArchiveTestHelpers.DeterministicGuid(81);

			byte[] plainPayload = ArchiveTestHelpers.DeterministicBytes(32, 29);
			byte[] variantPayload = ArchiveTestHelpers.DeterministicBytes(32, 30);

			using (TestArchive plain = RuntimeTestHelpers.MemoryArchive(
				"plain",
				new[] { RuntimeTestHelpers.MakeEntry(plainGuid, "hero", "Raw", AssetLinkTags.VFSLink, "plain.bin", plainPayload) },
				new Dictionary<Guid, byte[]> { { plainGuid, plainPayload } }))
			using (TestArchive chain = RuntimeTestHelpers.MemoryArchive(
				"chain",
				new[] { RuntimeTestHelpers.MakeEntry(variantGuid, "hero.high", "Raw", AssetLinkTags.VFSLink, "variant.bin", variantPayload) },
				new Dictionary<Guid, byte[]> { { variantGuid, variantPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(0, variantGuid) }) }))
			{
				// Plain entry mounts at a far higher priority — the authored
				// chainlink still wins name resolution (spec §4.2).
				_runtime.Mount(plain, priority: 100);
				_runtime.Mount(chain, priority: 0);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet("hero", out record));
				Assert.AreEqual(variantGuid, record.Guid);
			}
		}

		[Test]
		public void GetVariants_MergesChainlinksAcrossArchives()
		{
			Guid lowGuid = ArchiveTestHelpers.DeterministicGuid(90);
			Guid highGuid = ArchiveTestHelpers.DeterministicGuid(91);

			byte[] lowPayload = ArchiveTestHelpers.DeterministicBytes(32, 31);
			byte[] highPayload = ArchiveTestHelpers.DeterministicBytes(32, 32);

			using (TestArchive low = RuntimeTestHelpers.MemoryArchive(
				"low",
				new[] { RuntimeTestHelpers.MakeEntry(lowGuid, "hero.low", "Raw", AssetLinkTags.VFSLink, "low.bin", lowPayload) },
				new Dictionary<Guid, byte[]> { { lowGuid, lowPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(5, lowGuid) }) }))
			using (TestArchive high = RuntimeTestHelpers.MemoryArchive(
				"high",
				new[] { RuntimeTestHelpers.MakeEntry(highGuid, "hero.high", "Raw", AssetLinkTags.VFSLink, "high.bin", highPayload) },
				new Dictionary<Guid, byte[]> { { highGuid, highPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(1, highGuid) }) }))
			{
				_runtime.Mount(low, priority: 100);
				_runtime.Mount(high, priority: 0);

				// Merged across archives, ascending priority regardless of mount order.
				IReadOnlyList<IAssetRecord> variants = _runtime.GetVariants("hero");

				Assert.AreEqual(2, variants.Count);
				Assert.AreEqual(highGuid, variants[0].Guid);
				Assert.AreEqual(lowGuid, variants[1].Guid);
			}
		}

		[Test]
		public void GetVariants_IncludesPlainEntriesAfterChainlink()
		{
			Guid variantGuid = ArchiveTestHelpers.DeterministicGuid(100);
			Guid plainGuid = ArchiveTestHelpers.DeterministicGuid(101);

			byte[] variantPayload = ArchiveTestHelpers.DeterministicBytes(32, 33);
			byte[] plainPayload = ArchiveTestHelpers.DeterministicBytes(32, 34);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"mixed",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(variantGuid, "hero.high", "Raw", AssetLinkTags.VFSLink, "variant.bin", variantPayload),
					RuntimeTestHelpers.MakeEntry(plainGuid, "hero", "Raw", AssetLinkTags.VFSLink, "plain.bin", plainPayload),
				},
				new Dictionary<Guid, byte[]> { { variantGuid, variantPayload }, { plainGuid, plainPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(0, variantGuid) }) }))
			{
				_runtime.Mount(archive);

				IReadOnlyList<IAssetRecord> variants = _runtime.GetVariants("hero");

				Assert.AreEqual(2, variants.Count);
				Assert.AreEqual(variantGuid, variants[0].Guid);
				Assert.AreEqual(plainGuid, variants[1].Guid);
			}
		}

		[Test]
		public void GetVariants_UnregisteredName_ReturnsEmpty()
		{
			Assert.AreEqual(0, _runtime.GetVariants("nope").Count);
			Assert.AreEqual(0, _runtime.GetVariants(null).Count);
		}

		[Test]
		public void Unmount_Null_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => _runtime.Unmount(null));
		}

		[Test]
		public void Unmount_NotMounted_Succeeds()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(110);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(32, 35);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				UnmountResult result = _runtime.Unmount(archive);

				Assert.IsTrue(result.Success);
			}
		}

		[Test]
		public void Unmount_RemovesAllRecords()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(120);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(121);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(32, 36);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(32, 37);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(guidA, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payloadA),
					RuntimeTestHelpers.MakeEntry(guidB, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", payloadB),
				},
				new Dictionary<Guid, byte[]> { { guidA, payloadA }, { guidB, payloadB } }))
			{
				_runtime.Mount(archive);

				UnmountResult result = _runtime.Unmount(archive);
				Assert.IsTrue(result.Success);
				Assert.AreEqual(0, result.Offenders.Length);

				IAssetRecord record;
				Assert.IsFalse(_runtime.TryGet(guidA, out record));
				Assert.IsFalse(_runtime.TryGet(guidB, out record));
				Assert.IsFalse(_runtime.TryGet("a", out record));
			}
		}

		[Test]
		public void Unmount_Refuses_WithNamedOffenders()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(130);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(32, 38);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> reference = _runtime.Acquire(guid);
				Assert.IsNotNull(reference);

				UnmountResult result = _runtime.Unmount(archive);

				Assert.IsFalse(result.Success);
				Assert.AreEqual(1, result.Offenders.Length);
				Assert.AreEqual(guid, result.Offenders[0].Guid);
				Assert.AreEqual("hero", result.Offenders[0].Name);
				Assert.AreEqual(1, result.Offenders[0].ActiveReferenceCount);

				// Named in the message too (guid "N" form + name).
				StringAssert.Contains(guid.ToString("N"), result.ToString());
				StringAssert.Contains("hero", result.ToString());

				// Nothing was unregistered on refusal.
				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));

				reference.Dispose();

				// After release the unmount succeeds.
				Assert.IsTrue(_runtime.Unmount(archive).Success);
				Assert.IsFalse(_runtime.TryGet(guid, out record));
			}
		}

		[Test]
		public void Unmount_Refuses_NamesTransitiveDependencyOffender()
		{
			// Dependency lives in a different archive than its dependent.
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(140);
			Guid matGuid = ArchiveTestHelpers.DeterministicGuid(141);

			byte[] texPayload = ArchiveTestHelpers.DeterministicBytes(32, 39);
			byte[] matPayload = ArchiveTestHelpers.DeterministicBytes(32, 40);

			using (TestArchive textures = RuntimeTestHelpers.MemoryArchive(
				"textures",
				new[] { RuntimeTestHelpers.MakeEntry(texGuid, "texture", "Raw", AssetLinkTags.VFSLink, "tex.bin", texPayload) },
				new Dictionary<Guid, byte[]> { { texGuid, texPayload } }))
			using (TestArchive materials = RuntimeTestHelpers.MemoryArchive(
				"materials",
				new[] { RuntimeTestHelpers.MakeEntry(matGuid, "material", "Raw", AssetLinkTags.VFSLink, "mat.bin", matPayload) },
				new Dictionary<Guid, byte[]> { { matGuid, matPayload } },
				dependencies: new[] { new DependencyEdge(matGuid, new[] { texGuid }) }))
			{
				_runtime.Mount(textures);
				_runtime.Mount(materials);

				IAssetRef<object> mat = _runtime.Acquire(matGuid);
				Assert.IsNotNull(mat);

				// The texture has no direct lease, but it is held transitively —
				// unmounting its archive must refuse and name it.
				UnmountResult result = _runtime.Unmount(textures);

				Assert.IsFalse(result.Success);
				Assert.AreEqual(1, result.Offenders.Length);
				Assert.AreEqual(texGuid, result.Offenders[0].Guid);
				Assert.AreEqual("texture", result.Offenders[0].Name);

				mat.Dispose();
			}
		}

		[Test]
		public void GuidStability_AcrossUnmountRemount()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(150);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(32, 41);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));

				// Consumer caches the guid.
				Guid cachedGuid = record.Guid;

				Assert.IsTrue(_runtime.Unmount(archive).Success);
				Assert.IsFalse(_runtime.TryGet(cachedGuid, out record));

				// Remount — the cached guid is valid again (no minting).
				Assert.IsTrue(_runtime.Mount(archive));
				Assert.IsTrue(_runtime.TryGet(cachedGuid, out record));
				Assert.AreEqual(guid, record.Guid);
				Assert.AreEqual("hero", record.Name);

				// And it loads again.
				IAssetRef<object> reference = _runtime.Acquire(cachedGuid);
				Assert.IsNotNull(reference);
				CollectionAssert.AreEqual(payload, (byte[])reference.Value);
				reference.Dispose();
			}
		}
	}
}
