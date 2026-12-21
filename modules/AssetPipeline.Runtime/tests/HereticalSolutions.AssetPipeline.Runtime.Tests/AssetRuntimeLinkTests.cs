using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// The six link kinds: immutable records, runtime-resolved indirection
	/// (single resolution path), OSLink content-root reads, RTLink hand-off,
	/// Symlink/Hardlink aliasing, Chainlink variant selection.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeLinkTests
	{
		private AssetRuntime _runtime;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
		}

		[Test]
		public void LinkRecords_AreImmutable_AndRoundTripTags()
		{
			VFSLink vfs = new VFSLink("a/b.bin");
			Assert.AreEqual(AssetLinkKind.VFSLink, vfs.Kind);
			Assert.AreEqual("a/b.bin", vfs.Path);

			OSLink os = new OSLink("loose/c.bin");
			Assert.AreEqual(AssetLinkKind.OSLink, os.Kind);
			Assert.AreEqual("loose/c.bin", os.RelativePath);

			object instance = new object();
			RTLink rt = new RTLink(instance);
			Assert.AreEqual(AssetLinkKind.RTLink, rt.Kind);
			Assert.AreSame(instance, rt.Instance);

			Symlink sym = new Symlink("hero");
			Assert.AreEqual(AssetLinkKind.Symlink, sym.Kind);
			Assert.AreEqual("hero", sym.TargetName);

			Guid target = ArchiveTestHelpers.DeterministicGuid(500);
			Hardlink hard = new Hardlink(target);
			Assert.AreEqual(AssetLinkKind.Hardlink, hard.Kind);
			Assert.AreEqual(target, hard.TargetGuid);

			ChainlinkVariant[] variants = { new ChainlinkVariant(2, target) };
			Chainlink chain = new Chainlink("hero", variants);
			Assert.AreEqual(AssetLinkKind.Chainlink, chain.Kind);
			Assert.AreEqual("hero", chain.Name);
			Assert.AreEqual(1, chain.Variants.Length);

			// Immutable: mutating the source array does not affect the link.
			variants[0] = new ChainlinkVariant(9, ArchiveTestHelpers.DeterministicGuid(501));
			Assert.AreEqual(2, chain.Variants[0].Priority);

			// Tag round-trip for all six kinds.
			for (int i = 0; i <= 5; i++)
			{
				string tag = AssetLinkTags.ToTag((AssetLinkKind)i);

				AssetLinkKind parsed;
				Assert.IsTrue(AssetLinkTags.TryParse(tag, out parsed));
				Assert.AreEqual((AssetLinkKind)i, parsed);
			}

			// Null/empty tags parse as VFSLink (plain payload); unknown tags fail.
			AssetLinkKind kind;
			Assert.IsTrue(AssetLinkTags.TryParse(null, out kind));
			Assert.AreEqual(AssetLinkKind.VFSLink, kind);
			Assert.IsFalse(AssetLinkTags.TryParse("TeleportLink", out kind));
		}

		[Test]
		public void OSLink_LoadsFromContentRoot()
		{
			string root = RuntimeTestHelpers.CreateContentRoot();

			try
			{
				Directory.CreateDirectory(Path.Combine(root, "sub"));

				byte[] payload = ArchiveTestHelpers.DeterministicBytes(128, 80);
				File.WriteAllBytes(Path.Combine(root, "sub", "file.bin"), payload);

				Guid guid = ArchiveTestHelpers.DeterministicGuid(510);

				AssetRuntime runtime = new AssetRuntime(new AssetRuntimeSettings
				{
					ContentRoot = root,
				});

				using (var archive = RuntimeTestHelpers.MemoryArchive(
					"loose",
					new[] { RuntimeTestHelpers.MakeEntry(guid, "loose", "Raw", AssetLinkTags.OSLink, "sub/file.bin", payload) },
					new Dictionary<Guid, byte[]>())) // no in-archive payload — the OS file serves it
				{
					runtime.Mount(archive);

					IAssetRef<byte[]> reference = runtime.Acquire<byte[]>(guid);

					Assert.IsNotNull(reference);
					CollectionAssert.AreEqual(payload, reference.Value);

					reference.Dispose();
				}
			}
			finally
			{
				RuntimeTestHelpers.CleanupPath(root);
			}
		}

		[Test]
		public void OSLink_WithoutContentRoot_FailsExplicitly()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(520);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 81);

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"loose",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "loose", "Raw", AssetLinkTags.OSLink, "file.bin", payload) },
				new Dictionary<Guid, byte[]>()))
			{
				_runtime.Mount(archive);

				AssetLoadException exception = Assert.Throws<AssetLoadException>(() => _runtime.Acquire(guid));
				StringAssert.Contains("content root", exception.Message);
			}
		}

		[Test]
		public void RTLink_HandsOffInMemoryInstance()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(530);

			object instance = new StringBuilder("live");

			Assert.IsTrue(_runtime.RegisterInstance(guid, "live", "custom", instance));

			// Second registration of the same guid fails (no minting, no clobbering).
			Assert.IsFalse(_runtime.RegisterInstance(guid, "live2", "custom", new object()));

			IAssetRef<StringBuilder> reference = _runtime.Acquire<StringBuilder>(guid);

			Assert.IsNotNull(reference);
			Assert.AreSame(instance, reference.Value); // the very instance handed over

			IAssetRecord record;
			Assert.IsTrue(_runtime.TryGet(guid, out record));
			Assert.AreEqual(AssetLinkKind.RTLink, record.Link.Kind);
			Assert.IsTrue(record.IsLoaded);

			reference.Dispose();
			Assert.IsFalse(record.IsLoaded);

			// Unregister only works at refcount zero.
			Assert.IsTrue(_runtime.UnregisterInstance(guid));
			Assert.IsFalse(_runtime.TryGet(guid, out record));
		}

		[Test]
		public void RTLink_Unregister_RefusesWhileReferenced()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(540);

			_runtime.RegisterInstance(guid, "live", "custom", new object());

			IAssetRef<object> reference = _runtime.Acquire(guid);
			Assert.IsNotNull(reference);

			Assert.IsFalse(_runtime.UnregisterInstance(guid));

			reference.Dispose();

			Assert.IsTrue(_runtime.UnregisterInstance(guid));
		}

		[Test]
		public void Symlink_ResolvesThroughNameIndex()
		{
			Guid heroGuid = ArchiveTestHelpers.DeterministicGuid(550);
			Guid aliasGuid = ArchiveTestHelpers.DeterministicGuid(551);

			byte[] heroPayload = ArchiveTestHelpers.DeterministicBytes(64, 82);

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(heroGuid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", heroPayload),
					// Symlink entries encode their target in the Name field.
					RuntimeTestHelpers.MakeEntry(aliasGuid, "hero", "Raw", AssetLinkTags.Symlink, "alias.hero", new byte[0]),
				},
				new Dictionary<Guid, byte[]> { { heroGuid, heroPayload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<byte[]> alias = _runtime.Acquire<byte[]>(aliasGuid);

				Assert.IsNotNull(alias);
				CollectionAssert.AreEqual(heroPayload, alias.Value);

				// The alias shares the target's cached payload.
				IAssetRef<object> direct = _runtime.Acquire(heroGuid);
				Assert.IsTrue(ReferenceEquals(alias.Value, direct.Value));

				direct.Dispose();
				alias.Dispose();
			}
		}

		[Test]
		public void Hardlink_ResolvesThroughGuidIndex()
		{
			Guid heroGuid = ArchiveTestHelpers.DeterministicGuid(560);
			Guid aliasGuid = ArchiveTestHelpers.DeterministicGuid(561);

			byte[] heroPayload = ArchiveTestHelpers.DeterministicBytes(64, 83);

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(heroGuid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", heroPayload),
					// Hardlink entries encode their target guid as the path.
					RuntimeTestHelpers.MakeEntry(aliasGuid, "hero.alias", "Raw", AssetLinkTags.Hardlink, "guid:" + heroGuid.ToString("N"), new byte[0]),
				},
				new Dictionary<Guid, byte[]> { { heroGuid, heroPayload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<byte[]> alias = _runtime.Acquire<byte[]>(aliasGuid);

				Assert.IsNotNull(alias);
				CollectionAssert.AreEqual(heroPayload, alias.Value);

				alias.Dispose();
			}
		}

		[Test]
		public void Symlink_Dangling_FailsExplicitly()
		{
			Guid aliasGuid = ArchiveTestHelpers.DeterministicGuid(570);

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(aliasGuid, "missing.target", "Raw", AssetLinkTags.Symlink, "alias", new byte[0]),
				},
				new Dictionary<Guid, byte[]>()))
			{
				_runtime.Mount(archive);

				Assert.Throws<AssetLoadException>(() => _runtime.Acquire(aliasGuid));
			}
		}

		[Test]
		public void Hardlink_LongChain_Bounded_ByMaxAliasDepth()
		{
			// Chain: link0 → link1 → … → link39, no terminal payload. The default
			// depth guard (32) must fail the load explicitly instead of walking
			// forever. Hardlinks carry guid targets, so a baked chain is
			// representable.
			const int chainLength = 40;

			ArchiveEntry[] entries = new ArchiveEntry[chainLength];

			for (int i = 0; i < chainLength; i++)
			{
				Guid guid = ArchiveTestHelpers.DeterministicGuid(6000 + i);

				string targetPath = i + 1 < chainLength
					? "guid:" + ArchiveTestHelpers.DeterministicGuid(6000 + i + 1).ToString("N")
					: "guid:" + ArchiveTestHelpers.DeterministicGuid(9999).ToString("N"); // dangling tail

				entries[i] = RuntimeTestHelpers.MakeEntry(
					guid,
					"link" + i,
					"Raw",
					AssetLinkTags.Hardlink,
					targetPath,
					new byte[0]);
			}

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"aliases",
				entries,
				new Dictionary<Guid, byte[]>()))
			{
				_runtime.Mount(archive);

				// Depth guard trips before the dangling tail is reached.
				Assert.Throws<AssetLoadException>(
					() => _runtime.Acquire(ArchiveTestHelpers.DeterministicGuid(6000)));
			}
		}

		[Test]
		public void Hardlink_SelfCycle_FailsExplicitly()
		{
			// An entry hardlinking itself: the visited set terminates the walk.
			Guid guid = ArchiveTestHelpers.DeterministicGuid(580);

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(guid, "loop", "Raw", AssetLinkTags.Hardlink, "guid:" + guid.ToString("N"), new byte[0]),
				},
				new Dictionary<Guid, byte[]>()))
			{
				_runtime.Mount(archive);

				AssetLoadException exception = Assert.Throws<AssetLoadException>(() => _runtime.Acquire(guid));
				StringAssert.Contains("cycle", exception.Message);
			}
		}

		[Test]
		public void ChainlinkEntry_AcquireResolvesFirstAvailableVariant()
		{
			// An entry baked with the Chainlink tag resolves by name through the
			// manifest chainlink table to the first available variant.
			Guid variantGuid = ArchiveTestHelpers.DeterministicGuid(590);
			Guid chainGuid = ArchiveTestHelpers.DeterministicGuid(591);

			byte[] variantPayload = ArchiveTestHelpers.DeterministicBytes(64, 84);

			using (var archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(variantGuid, "hero.high", "Raw", AssetLinkTags.VFSLink, "hero.high.bin", variantPayload),
					RuntimeTestHelpers.MakeEntry(chainGuid, "hero", "Raw", AssetLinkTags.Chainlink, "hero.chain", new byte[0]),
				},
				new Dictionary<Guid, byte[]> { { variantGuid, variantPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(0, variantGuid) }) }))
			{
				_runtime.Mount(archive);

				// Name resolution goes through the chainlink to the variant…
				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet("hero", out record));
				Assert.AreEqual(variantGuid, record.Guid);

				// …and acquiring the chainlink entry's own guid fails loudly: a
				// chainlink is not itself loadable.
				Assert.Throws<AssetLoadException>(() => _runtime.Acquire(chainGuid));
			}
		}
	}
}
