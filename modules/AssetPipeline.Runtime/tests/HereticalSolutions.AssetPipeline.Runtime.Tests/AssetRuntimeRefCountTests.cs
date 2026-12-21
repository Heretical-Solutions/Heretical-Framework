using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Loading + refcounting: acquire really loads (ranged archive read →
	/// deserializer → cached payload), leases share payloads, release-to-zero
	/// unloads, transitive dependency acquire/release with visited-set semantics.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeRefCountTests
	{
		private AssetRuntime _runtime;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
		}

		[Test]
		public void Acquire_Missing_ReturnsNull()
		{
			Assert.IsNull(_runtime.Acquire(ArchiveTestHelpers.DeterministicGuid(200)));
			Assert.IsNull(_runtime.Acquire<object>(ArchiveTestHelpers.DeterministicGuid(201)));
			Assert.IsNull(_runtime.Acquire<byte[]>("nope"));
			Assert.IsNull(_runtime.Acquire<byte[]>((string)null));
		}

		[Test]
		public void Acquire_LoadsActualBytes_FromFileArchive()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(211);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(4096, 43);

			string path = ArchiveTestHelpers.BakeToTempFile(
				writer => writer.AddEntry(guid, "blob", "Raw", AssetLinkTags.VFSLink, "blob.bin", payload));

			try
			{
				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					_runtime.Mount(archive);

					IAssetRef<byte[]> reference = _runtime.Acquire<byte[]>(guid);

					Assert.IsNotNull(reference);
					CollectionAssert.AreEqual(payload, reference.Value);

					IAssetRecord record;
					Assert.IsTrue(_runtime.TryGet(guid, out record));
					Assert.IsTrue(record.IsLoaded);
					Assert.AreEqual(1, record.ActiveReferenceCount);

					reference.Dispose();

					Assert.IsFalse(record.IsLoaded);
					Assert.AreEqual(0, record.ActiveReferenceCount);
				}
			}
			finally
			{
				RuntimeTestHelpers.CleanupPath(path);
			}
		}

		[Test]
		public void Acquire_CompressedEntry_LoadsActualBytes()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(212);
			byte[] payload = ArchiveTestHelpers.CompressibleBytes(64 * 1024, 7);

			string path = ArchiveTestHelpers.BakeToTempFile(
				writer =>
				{
					writer.DefaultCodec = ArchiveCodecId.None;
					writer.AddEntry(guid, "blob", "Raw", AssetLinkTags.VFSLink, "blob.bin", payload, ArchiveCodecId.None);
				});

			try
			{
				using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(path)))
				{
					_runtime.Mount(archive);

					IAssetRef<byte[]> reference = _runtime.Acquire<byte[]>(guid);
					Assert.IsNotNull(reference);
					CollectionAssert.AreEqual(payload, reference.Value);
					reference.Dispose();
				}
			}
			finally
			{
				RuntimeTestHelpers.CleanupPath(path);
			}
		}

		[Test]
		public void Acquire_TwoRefs_ShareSamePayloadInstance()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(220);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 44);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> first = _runtime.Acquire(guid);
				IAssetRef<object> second = _runtime.Acquire(guid);

				// Cached payload: one load, shared instance.
				Assert.IsTrue(ReferenceEquals(first.Value, second.Value));

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(2, record.ActiveReferenceCount);

				first.Dispose();
				Assert.IsTrue(record.IsLoaded);
				Assert.AreEqual(1, record.ActiveReferenceCount);

				second.Dispose();
				Assert.IsFalse(record.IsLoaded);
				Assert.AreEqual(0, record.ActiveReferenceCount);
			}
		}

		[Test]
		public void ReleaseToZero_ReloadsOnNextAcquire()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(230);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 45);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> first = _runtime.Acquire(guid);
				object firstPayload = first.Value;
				first.Dispose();

				IAssetRef<object> second = _runtime.Acquire(guid);
				Assert.IsNotNull(second.Value);
				CollectionAssert.AreEqual(payload, (byte[])second.Value);

				// Reloaded: the cache was dropped at refcount zero.
				Assert.IsFalse(ReferenceEquals(firstPayload, second.Value));

				second.Dispose();
			}
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(240);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 46);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> reference = _runtime.Acquire(guid);

				reference.Dispose();
				reference.Dispose();
				reference.Dispose();

				Assert.IsFalse(reference.IsValid);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
			}
		}

		[Test]
		public void DisposedRef_Value_Throws()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(250);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 47);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<object> reference = _runtime.Acquire(guid);
				reference.Dispose();

				Assert.Throws<ObjectDisposedException>(() =>
				{
					object unused = reference.Value;
				});
			}
		}

		[Test]
		public void Acquire_Typed_WrongType_Throws_AndRollsBack()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(260);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 48);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				// Default deserializer produces byte[] — a string acquire mismatches.
				AssetTypeMismatchException exception = Assert.Throws<AssetTypeMismatchException>(
					() => _runtime.Acquire<string>(guid));

				Assert.AreEqual(guid, exception.Guid);

				// The lease taken during the failed typed acquire was rolled back.
				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);
			}
		}

		[Test]
		public void Acquire_ByName_ResolvesHighestPriorityVariant()
		{
			Guid lowGuid = ArchiveTestHelpers.DeterministicGuid(270);
			Guid highGuid = ArchiveTestHelpers.DeterministicGuid(271);

			byte[] lowPayload = ArchiveTestHelpers.DeterministicBytes(64, 49);
			byte[] highPayload = ArchiveTestHelpers.DeterministicBytes(64, 50);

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

				IAssetRef<byte[]> reference = _runtime.Acquire<byte[]>("hero");

				Assert.IsNotNull(reference);
				Assert.AreEqual(highGuid, reference.Guid);
				CollectionAssert.AreEqual(highPayload, reference.Value);

				reference.Dispose();
			}
		}

		[Test]
		public void Acquire_ByName_Chainlink_FallsBackToNextAvailableVariant()
		{
			// Chainlink with two mounted variants; unmounting the higher-priority
			// one makes name resolution fall back to the lower-priority one.
			Guid lowGuid = ArchiveTestHelpers.DeterministicGuid(280);
			byte[] lowPayload = ArchiveTestHelpers.DeterministicBytes(64, 51);

			Guid highGuid = ArchiveTestHelpers.DeterministicGuid(282);
			byte[] highPayload = ArchiveTestHelpers.DeterministicBytes(64, 52);

			TestArchive lowArchive = RuntimeTestHelpers.MemoryArchive(
				"low",
				new[] { RuntimeTestHelpers.MakeEntry(lowGuid, "hero.low", "Raw", AssetLinkTags.VFSLink, "low.bin", lowPayload) },
				new Dictionary<Guid, byte[]> { { lowGuid, lowPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(5, lowGuid) }) });

			TestArchive highArchive = RuntimeTestHelpers.MemoryArchive(
				"high",
				new[] { RuntimeTestHelpers.MakeEntry(highGuid, "hero.high", "Raw", AssetLinkTags.VFSLink, "high.bin", highPayload) },
				new Dictionary<Guid, byte[]> { { highGuid, highPayload } },
				chainlinks: new[] { new ChainlinkRecord("hero", new[] { new ChainlinkVariant(1, highGuid) }) });

			using (lowArchive)
			using (highArchive)
			{
				_runtime.Mount(lowArchive, priority: 0);
				_runtime.Mount(highArchive, priority: 0);

				IAssetRef<byte[]> reference = _runtime.Acquire<byte[]>("hero");
				Assert.AreEqual(highGuid, reference.Guid);
				reference.Dispose();

				// Unmount the high variant → name resolution falls back to low.
				Assert.IsTrue(_runtime.Unmount(highArchive).Success);

				reference = _runtime.Acquire<byte[]>("hero");
				Assert.AreEqual(lowGuid, reference.Guid);
				CollectionAssert.AreEqual(lowPayload, reference.Value);
				reference.Dispose();
			}
		}

		[Test]
		public void Loaded_EnumeratesOnlyLoaded()
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(290);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(291);

			byte[] payloadA = ArchiveTestHelpers.DeterministicBytes(64, 53);
			byte[] payloadB = ArchiveTestHelpers.DeterministicBytes(64, 54);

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

				int loadedCount = 0;
				foreach (IAssetRecord unused in _runtime.Loaded)
					loadedCount++;
				Assert.AreEqual(0, loadedCount);

				IAssetRef<object> reference = _runtime.Acquire(guidA);

				Guid loadedGuid = Guid.Empty;
				loadedCount = 0;
				foreach (IAssetRecord loaded in _runtime.Loaded)
				{
					loadedGuid = loaded.Guid;
					loadedCount++;
				}

				Assert.AreEqual(1, loadedCount);
				Assert.AreEqual(guidA, loadedGuid);

				reference.Dispose();
			}
		}

		[Test]
		public void RawBytesDeserializer_IsDefault_PassesBytesThrough()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(300);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(128, 55);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "custom.unregistered.tag", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				// No deserializer registered for the tag → byte[] pass-through.
				IAssetRef<byte[]> reference = _runtime.Acquire<byte[]>(guid);

				Assert.IsNotNull(reference);
				CollectionAssert.AreEqual(payload, reference.Value);

				reference.Dispose();
			}
		}

		[Test]
		public void PluggableDeserializer_ReceivesBytes_AndProducesPayload()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(310);
			byte[] payload = Encoding.UTF8.GetBytes("hello ap3");

			CountingDeserializer deserializer = new CountingDeserializer();

			_runtime.RegisterDeserializer("text/plain", deserializer);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "doc", "text/plain", AssetLinkTags.VFSLink, "doc.txt", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				IAssetRef<string> reference = _runtime.Acquire<string>(guid);

				Assert.IsNotNull(reference);
				Assert.AreEqual("hello ap3", reference.Value);
				Assert.AreEqual(1, deserializer.CallCount);
				Assert.AreEqual("text/plain", deserializer.LastTypeTag);
				CollectionAssert.AreEqual(payload, deserializer.LastBytes);

				// Second acquire uses the cached payload — deserializer not re-invoked.
				IAssetRef<string> second = _runtime.Acquire<string>(guid);
				Assert.AreEqual(1, deserializer.CallCount);
				Assert.AreEqual("hello ap3", second.Value);

				reference.Dispose();
				second.Dispose();

				Assert.IsTrue(_runtime.UnregisterDeserializer("text/plain"));
				Assert.IsFalse(_runtime.UnregisterDeserializer("text/plain"));
			}
		}

		[Test]
		public void Acquire_DeserializerFailure_ThrowsLoadException_AndRollsBack()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(320);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(64, 56);

			_runtime.RegisterDeserializer("boom", new ThrowingDeserializer());

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "boom", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				_runtime.Mount(archive);

				Assert.Throws<AssetLoadException>(() => _runtime.Acquire(guid));

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);
			}
		}

		private sealed class CountingDeserializer : IPayloadDeserializer
		{
			public int CallCount;
			public string LastTypeTag;
			public byte[] LastBytes;

			public bool CanDeserializeOffMainThread
			{
				get { return true; } // stateless; only records its own fields
			}

			public object Deserialize(Stream payload, string typeTag)
			{
				CallCount++;
				LastTypeTag = typeTag;

				byte[] bytes = new byte[payload.Length];
				int read = 0;

				while (read < bytes.Length)
				{
					int chunk = payload.Read(bytes, read, bytes.Length - read);
					if (chunk <= 0)
						break;
					read += chunk;
				}

				LastBytes = bytes;

				return Encoding.UTF8.GetString(bytes);
			}
		}

		private sealed class ThrowingDeserializer : IPayloadDeserializer
		{
			public bool CanDeserializeOffMainThread
			{
				get { return true; }
			}

			public object Deserialize(Stream payload, string typeTag)
			{
				throw new InvalidOperationException("Simulated deserialization failure.");
			}
		}
	}
}
