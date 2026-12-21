using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Dependency DAG: transitive acquire/release over manifest edges with
	/// visited-set semantics (no recursion, no double-counting on diamonds),
	/// shared-dependency bookkeeping, deep chains, cycle rejection.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeDependencyTests
	{
		private AssetRuntime _runtime;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
		}

		[Test]
		public void Acquire_LoadsDependenciesTransitively()
		{
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(400);
			Guid matGuid = ArchiveTestHelpers.DeterministicGuid(401);

			byte[] texPayload = ArchiveTestHelpers.DeterministicBytes(64, 60);
			byte[] matPayload = ArchiveTestHelpers.DeterministicBytes(64, 61);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(texGuid, "texture", "Raw", AssetLinkTags.VFSLink, "tex.bin", texPayload),
					RuntimeTestHelpers.MakeEntry(matGuid, "material", "Raw", AssetLinkTags.VFSLink, "mat.bin", matPayload),
				},
				new Dictionary<Guid, byte[]> { { texGuid, texPayload }, { matGuid, matPayload } },
				dependencies: new[] { new DependencyEdge(matGuid, new[] { texGuid }) }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> mat = _runtime.Acquire(matGuid);

				// Both loaded; the dependency was loaded with real bytes.
				IAssetRecord texRecord;
				IAssetRecord matRecord;
				Assert.IsTrue(_runtime.TryGet(texGuid, out texRecord));
				Assert.IsTrue(_runtime.TryGet(matGuid, out matRecord));
				Assert.IsTrue(texRecord.IsLoaded);
				Assert.IsTrue(matRecord.IsLoaded);
				Assert.AreEqual(1, texRecord.ActiveReferenceCount);

				CollectionAssert.AreEqual(matPayload, (byte[])mat.Value);

				mat.Dispose();

				Assert.IsFalse(texRecord.IsLoaded);
				Assert.IsFalse(matRecord.IsLoaded);
				Assert.AreEqual(0, texRecord.ActiveReferenceCount);
			}
		}

		[Test]
		public void Release_UnloadsDependenciesNotUsedByOthers()
		{
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(410);
			Guid matGuid = ArchiveTestHelpers.DeterministicGuid(411);

			byte[] texPayload = ArchiveTestHelpers.DeterministicBytes(64, 62);
			byte[] matPayload = ArchiveTestHelpers.DeterministicBytes(64, 63);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(texGuid, "texture", "Raw", AssetLinkTags.VFSLink, "tex.bin", texPayload),
					RuntimeTestHelpers.MakeEntry(matGuid, "material", "Raw", AssetLinkTags.VFSLink, "mat.bin", matPayload),
				},
				new Dictionary<Guid, byte[]> { { texGuid, texPayload }, { matGuid, matPayload } },
				dependencies: new[] { new DependencyEdge(matGuid, new[] { texGuid }) }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> mat = _runtime.Acquire(matGuid);
				mat.Dispose();

				IAssetRecord texRecord;
				Assert.IsTrue(_runtime.TryGet(texGuid, out texRecord));
				Assert.IsFalse(texRecord.IsLoaded);
			}
		}

		[Test]
		public void Release_KeepsDependency_WhileOtherHolderAlive()
		{
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(420);
			Guid mat1Guid = ArchiveTestHelpers.DeterministicGuid(421);
			Guid mat2Guid = ArchiveTestHelpers.DeterministicGuid(422);

			byte[] texPayload = ArchiveTestHelpers.DeterministicBytes(64, 64);
			byte[] mat1Payload = ArchiveTestHelpers.DeterministicBytes(64, 65);
			byte[] mat2Payload = ArchiveTestHelpers.DeterministicBytes(64, 66);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(texGuid, "texture", "Raw", AssetLinkTags.VFSLink, "tex.bin", texPayload),
					RuntimeTestHelpers.MakeEntry(mat1Guid, "mat1", "Raw", AssetLinkTags.VFSLink, "m1.bin", mat1Payload),
					RuntimeTestHelpers.MakeEntry(mat2Guid, "mat2", "Raw", AssetLinkTags.VFSLink, "m2.bin", mat2Payload),
				},
				new Dictionary<Guid, byte[]>
				{
					{ texGuid, texPayload }, { mat1Guid, mat1Payload }, { mat2Guid, mat2Payload },
				},
				dependencies: new[]
				{
					new DependencyEdge(mat1Guid, new[] { texGuid }),
					new DependencyEdge(mat2Guid, new[] { texGuid }),
				}))
			{
				_runtime.Mount(archive);

				IAssetRef<object> mat1 = _runtime.Acquire(mat1Guid);
				IAssetRef<object> mat2 = _runtime.Acquire(mat2Guid);

				IAssetRecord texRecord;
				Assert.IsTrue(_runtime.TryGet(texGuid, out texRecord));
				Assert.AreEqual(2, texRecord.ActiveReferenceCount);

				// Release one material; the texture stays loaded for the other.
				mat1.Dispose();
				Assert.IsTrue(texRecord.IsLoaded);
				Assert.AreEqual(1, texRecord.ActiveReferenceCount);

				mat2.Dispose();
				Assert.IsFalse(texRecord.IsLoaded);
				Assert.AreEqual(0, texRecord.ActiveReferenceCount);
			}
		}

		[Test]
		public void TransitiveRelease_VisitedSet_BalancesOnDiamond()
		{
			// Diamond: A → B, A → C, B → D, C → D. D must end at exactly one
			// refcount increment per acquire of A, and zero after release.
			Guid a = ArchiveTestHelpers.DeterministicGuid(430);
			Guid b = ArchiveTestHelpers.DeterministicGuid(431);
			Guid c = ArchiveTestHelpers.DeterministicGuid(432);
			Guid d = ArchiveTestHelpers.DeterministicGuid(433);

			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 67);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"diamond",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", payload),
					RuntimeTestHelpers.MakeEntry(b, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", payload),
					RuntimeTestHelpers.MakeEntry(c, "c", "Raw", AssetLinkTags.VFSLink, "c.bin", payload),
					RuntimeTestHelpers.MakeEntry(d, "d", "Raw", AssetLinkTags.VFSLink, "d.bin", payload),
				},
				new Dictionary<Guid, byte[]> { { a, payload }, { b, payload }, { c, payload }, { d, payload } },
				dependencies: new[]
				{
					new DependencyEdge(a, new[] { b, c }),
					new DependencyEdge(b, new[] { d }),
					new DependencyEdge(c, new[] { d }),
				}))
			{
				_runtime.Mount(archive);

				IAssetRef<object> refA = _runtime.Acquire(a);

				IAssetRecord recordD;
				Assert.IsTrue(_runtime.TryGet(d, out recordD));

				// Visited-set semantics: D is incremented exactly once despite
				// being reachable through two paths.
				Assert.AreEqual(1, recordD.ActiveReferenceCount);

				refA.Dispose();

				Assert.AreEqual(0, recordD.ActiveReferenceCount);
				Assert.IsFalse(recordD.IsLoaded);

				IAssetRecord recordB;
				IAssetRecord recordC;
				IAssetRecord recordA;
				Assert.IsTrue(_runtime.TryGet(b, out recordB));
				Assert.IsTrue(_runtime.TryGet(c, out recordC));
				Assert.IsTrue(_runtime.TryGet(a, out recordA));
				Assert.AreEqual(0, recordA.ActiveReferenceCount);
				Assert.AreEqual(0, recordB.ActiveReferenceCount);
				Assert.AreEqual(0, recordC.ActiveReferenceCount);
			}
		}

		[Test]
		public void DeepDependencyChain_DoesNotOverflow()
		{
			// 2000-deep chain: g0 → g1 → … → g1999. Recursion would risk a stack
			// overflow; the iterative walk handles it.
			const int depth = 2000;

			Guid[] guids = new Guid[depth];
			ArchiveEntry[] entries = new ArchiveEntry[depth];
			Dictionary<Guid, byte[]> payloads = new Dictionary<Guid, byte[]>();
			DependencyEdge[] edges = new DependencyEdge[depth - 1];

			byte[] payload = ArchiveTestHelpers.DeterministicBytes(16, 68);

			for (int i = 0; i < depth; i++)
			{
				guids[i] = ArchiveTestHelpers.DeterministicGuid(5000 + i);

				entries[i] = RuntimeTestHelpers.MakeEntry(
					guids[i], "node" + i, "Raw", AssetLinkTags.VFSLink, "n" + i + ".bin", payload);

				payloads[guids[i]] = payload;

				if (i > 0)
					edges[i - 1] = new DependencyEdge(guids[i - 1], new[] { guids[i] });
			}

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"deep", entries, payloads, dependencies: edges))
			{
				_runtime.Mount(archive);

				IAssetRef<object> root = _runtime.Acquire(guids[0]);

				IAssetRecord leaf;
				Assert.IsTrue(_runtime.TryGet(guids[depth - 1], out leaf));
				Assert.IsTrue(leaf.IsLoaded);
				Assert.AreEqual(1, leaf.ActiveReferenceCount);

				root.Dispose();

				Assert.AreEqual(0, leaf.ActiveReferenceCount);
				Assert.IsFalse(leaf.IsLoaded);
			}
		}

		[Test]
		public void DependencyPayloads_AreActuallyLoadedBytes()
		{
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(440);
			Guid matGuid = ArchiveTestHelpers.DeterministicGuid(441);

			byte[] texPayload = ArchiveTestHelpers.DeterministicBytes(96, 69);
			byte[] matPayload = ArchiveTestHelpers.DeterministicBytes(48, 70);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(texGuid, "texture", "Raw", AssetLinkTags.VFSLink, "tex.bin", texPayload),
					RuntimeTestHelpers.MakeEntry(matGuid, "material", "Raw", AssetLinkTags.VFSLink, "mat.bin", matPayload),
				},
				new Dictionary<Guid, byte[]> { { texGuid, texPayload }, { matGuid, matPayload } },
				dependencies: new[] { new DependencyEdge(matGuid, new[] { texGuid }) }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> mat = _runtime.Acquire(matGuid);

				// The transitively loaded dependency carries real bytes.
				IAssetRef<byte[]> tex = _runtime.Acquire<byte[]>(texGuid);
				CollectionAssert.AreEqual(texPayload, tex.Value);

				tex.Dispose();
				mat.Dispose();
			}
		}

		[Test]
		public void Acquire_Failure_RollsBackWholeTree()
		{
			// Material depends on a texture whose payload is missing from the
			// archive: acquiring the material must not leak the material lease.
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(450);
			Guid matGuid = ArchiveTestHelpers.DeterministicGuid(451);

			byte[] matPayload = ArchiveTestHelpers.DeterministicBytes(64, 71);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"broken",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(texGuid, "texture", "Raw", AssetLinkTags.VFSLink, "tex.bin", new byte[8]),
					RuntimeTestHelpers.MakeEntry(matGuid, "material", "Raw", AssetLinkTags.VFSLink, "mat.bin", matPayload),
				},
				// The texture's bytes are deliberately absent from the payload map.
				new Dictionary<Guid, byte[]> { { matGuid, matPayload } },
				dependencies: new[] { new DependencyEdge(matGuid, new[] { texGuid }) }))
			{
				_runtime.Mount(archive);

				Assert.Throws<AssetLoadException>(() => _runtime.Acquire(matGuid));

				IAssetRecord matRecord;
				IAssetRecord texRecord;
				Assert.IsTrue(_runtime.TryGet(matGuid, out matRecord));
				Assert.IsTrue(_runtime.TryGet(texGuid, out texRecord));

				Assert.AreEqual(0, matRecord.ActiveReferenceCount);
				Assert.AreEqual(0, texRecord.ActiveReferenceCount);
				Assert.IsFalse(matRecord.IsLoaded);
				Assert.IsFalse(texRecord.IsLoaded);
			}
		}

		[Test]
		public void Mount_CrossArchiveDependency_Loads()
		{
			Guid texGuid = ArchiveTestHelpers.DeterministicGuid(470);
			Guid matGuid = ArchiveTestHelpers.DeterministicGuid(471);

			byte[] texPayload = ArchiveTestHelpers.DeterministicBytes(64, 72);
			byte[] matPayload = ArchiveTestHelpers.DeterministicBytes(64, 73);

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
				// Textures must mount first — the dependency target must exist in
				// the prospective mounted set at validation time.
				_runtime.Mount(textures);
				_runtime.Mount(materials);

				IAssetRef<object> mat = _runtime.Acquire(matGuid);

				IAssetRecord texRecord;
				Assert.IsTrue(_runtime.TryGet(texGuid, out texRecord));
				Assert.IsTrue(texRecord.IsLoaded);

				mat.Dispose();
				Assert.IsFalse(texRecord.IsLoaded);
			}
		}

		[Test]
		public void BakeTime_CycleRejection_WriterThrows()
		{
			// The bake-time gate (ArchiveWriter → ArchiveManifestValidator) rejects
			// dependency cycles before an archive can ever reach the runtime.
			Guid a = ArchiveTestHelpers.DeterministicGuid(460);
			Guid b = ArchiveTestHelpers.DeterministicGuid(461);

			Assert.Throws<ArchiveManifestValidationException>(() =>
				ArchiveTestHelpers.BakeToBytes(writer =>
				{
					writer.AddEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", new byte[] { 1 });
					writer.AddEntry(b, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", new byte[] { 2 });
					writer.AddDependencyEdge(a, new[] { b });
					writer.AddDependencyEdge(b, new[] { a });
				}));
		}
	}
}
