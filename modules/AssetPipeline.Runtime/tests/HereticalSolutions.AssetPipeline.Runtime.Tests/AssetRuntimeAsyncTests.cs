using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Async acquire (Stage 4, spec §4.3): handle lifecycle (progress, result,
	/// cancel), worker-thread vs. ticking-thread deserialization by declared
	/// thread affinity, cancel = release semantics (no dangling handle, no
	/// leaked payload), fault paths, and posted-callback pump behaviour.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeAsyncTests
	{
		private AssetRuntime _runtime;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
		}

		private static byte[] PayloadOf(IAssetRef<byte[]> reference)
		{
			return reference.Value;
		}

		private void Pump(IAsyncAssetRef<byte[]> handle, int maxTicks)
		{
			for (int i = 0; i < maxTicks; i++)
			{
				_runtime.TickAsyncCompletions();

				if (handle.IsCompleted || handle.IsCanceled || handle.Error != null)
					return;

				Thread.Sleep(1);
			}

			Assert.Fail("Async acquire did not reach a terminal state within "
				+ maxTicks + " ticks.");
		}

		private TestArchive MountPayloadArchive(
			Guid guid, string name, string typeTag, byte[] payload)
		{
			TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"async-a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, name, typeTag, AssetLinkTags.VFSLink, name + ".bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } });

			_runtime.Mount(archive);

			return archive;
		}

		// ------------------------------------------------------------
		// Happy path
		// ------------------------------------------------------------

		[Test]
		public void AcquireAsync_Missing_ReturnsNull()
		{
			Assert.IsNull(_runtime.AcquireAsync<byte[]>(ArchiveTestHelpers.DeterministicGuid(700)));
			Assert.IsNull(_runtime.AcquireAsync<byte[]>("nope"));
			Assert.IsNull(_runtime.AcquireAsync<byte[]>((string)null));
		}

		[Test]
		public void AcquireAsync_ByGuid_LoadsPayload_CompletesOnPump()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(701);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(512, 11);

			using (MountPayloadArchive(guid, "hero", "Raw", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				Assert.IsNotNull(handle);
				Assert.IsFalse(handle.IsCompleted);
				Assert.GreaterOrEqual(handle.Progress, 0f);

				Pump(handle, 5000);

				Assert.IsTrue(handle.IsCompleted);
				Assert.IsNull(handle.Error);
				Assert.IsFalse(handle.IsCanceled);
				Assert.AreEqual(1f, handle.Progress);

				using (IAssetRef<byte[]> reference = handle.Result())
				{
					CollectionAssert.AreEqual(payload, PayloadOf(reference));

					IAssetRecord record;
					Assert.IsTrue(_runtime.TryGet(guid, out record));
					Assert.IsTrue(record.IsLoaded);
					Assert.AreEqual(1, record.ActiveReferenceCount);
				}

				IAssetRecord after;
				Assert.IsTrue(_runtime.TryGet(guid, out after));
				Assert.IsFalse(after.IsLoaded);
				Assert.AreEqual(0, after.ActiveReferenceCount);
			}
		}

		[Test]
		public void AcquireAsync_ByName_ResolvesChainlinkAware()
		{
			Guid low = ArchiveTestHelpers.DeterministicGuid(702);
			Guid high = ArchiveTestHelpers.DeterministicGuid(703);
			byte[] lowPayload = ArchiveTestHelpers.DeterministicBytes(64, 21);
			byte[] highPayload = ArchiveTestHelpers.DeterministicBytes(64, 22);

			TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"async-b",
				new[]
				{
					RuntimeTestHelpers.MakeEntry(low, "v-low", "Raw", AssetLinkTags.VFSLink, "low.bin", lowPayload),
					RuntimeTestHelpers.MakeEntry(high, "v-high", "Raw", AssetLinkTags.VFSLink, "high.bin", highPayload),
				},
				new Dictionary<Guid, byte[]> { { low, lowPayload }, { high, highPayload } },
				new[] { new ChainlinkRecord("hero", new[]
				{
					new ChainlinkVariant(10, high),
					new ChainlinkVariant(0, low),
				}) });

			using (archive)
			{
				_runtime.Mount(archive);

				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>("hero");

				Assert.IsNotNull(handle);
				Pump(handle, 5000);

				using (IAssetRef<byte[]> reference = handle.Result())
				{
					CollectionAssert.AreEqual(lowPayload, reference.Value); // priority 0 wins
				}
			}
		}

		// ------------------------------------------------------------
		// Thread affinity
		// ------------------------------------------------------------

		[Test]
		public void AcquireAsync_ThreadSafeDeserializer_RunsOffMainThread()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(704);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 31);

			AffinityDeserializer deserializer = new AffinityDeserializer(true);

			_runtime.RegisterDeserializer("aff", deserializer);

			using (MountPayloadArchive(guid, "aff-asset", "aff", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				Pump(handle, 5000);

				Assert.IsTrue(handle.IsCompleted, "Error: " + handle.Error);

				using (IAssetRef<byte[]> reference = handle.Result())
				{
					CollectionAssert.AreEqual(payload, reference.Value);
				}

				Assert.AreNotEqual(Thread.CurrentThread.ManagedThreadId, deserializer.ThreadId,
					"A thread-safe deserializer must run off the ticking thread.");
			}
		}

		[Test]
		public void AcquireAsync_MainAffinityDeserializer_RunsOnTickingThread()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(705);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 32);

			AffinityDeserializer deserializer = new AffinityDeserializer(false);

			_runtime.RegisterDeserializer("aff", deserializer);

			using (MountPayloadArchive(guid, "aff-asset", "aff", payload))
			{
				int tickingThread = Thread.CurrentThread.ManagedThreadId;

				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				// No worker involvement: the load runs on the first pump tick.
				_runtime.TickAsyncCompletions();

				Assert.IsTrue(handle.IsCompleted, "Error: " + handle.Error);
				Assert.AreEqual(tickingThread, deserializer.ThreadId,
					"A main-affinity deserializer must run on the ticking thread.");

				using (IAssetRef<byte[]> reference = handle.Result())
				{
					CollectionAssert.AreEqual(payload, reference.Value);
				}
			}
		}

		// ------------------------------------------------------------
		// Cancellation
		// ------------------------------------------------------------

		[Test]
		public void AcquireAsync_CancelBeforeWork_LeavesNoLease()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(706);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 33);

			ManualWorkScheduler scheduler = new ManualWorkScheduler();

			AssetRuntime runtime = new AssetRuntime(new AssetRuntimeSettings
			{
				WorkScheduler = scheduler,
			});

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"async-c",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				runtime.Mount(archive);

				IAsyncAssetRef<byte[]> handle = runtime.AcquireAsync<byte[]>(guid);

				Assert.AreEqual(1, scheduler.QueuedCount, "Worker item must be queued.");

				handle.Cancel();

				Assert.IsTrue(handle.IsCanceled);
				Assert.IsFalse(handle.IsCompleted);

				// Late work + completion: the terminal race releases the lease.
				scheduler.RunAll();
				runtime.TickAsyncCompletions();
				runtime.TickAsyncCompletions();

				IAssetRecord record;
				Assert.IsTrue(runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount, "A cancelled handle must not leak a lease.");
				Assert.IsFalse(record.IsLoaded, "A cancelled handle must not leak a payload.");

				Assert.Throws<InvalidOperationException>(() => handle.Result());
			}
		}

		[Test]
		public void AcquireAsync_CancelAfterCompletion_ReleasesLease()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(707);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 34);

			using (MountPayloadArchive(guid, "hero", "Raw", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				Pump(handle, 5000);

				Assert.IsTrue(handle.IsCompleted);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(1, record.ActiveReferenceCount);

				handle.Cancel(); // cancel = release

				Assert.IsTrue(handle.IsCanceled);
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);

				Assert.Throws<InvalidOperationException>(() => handle.Result());
			}
		}

		[Test]
		public void AcquireAsync_DisposeAfterCompletion_ReleasesLease()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(708);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 35);

			using (MountPayloadArchive(guid, "hero", "Raw", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				Pump(handle, 5000);

				handle.Dispose();

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);
			}
		}

		[Test]
		public void AcquireAsync_DisposeWhileInFlight_LeavesNoLease()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(709);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 36);

			ManualWorkScheduler scheduler = new ManualWorkScheduler();

			AssetRuntime runtime = new AssetRuntime(new AssetRuntimeSettings
			{
				WorkScheduler = scheduler,
			});

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"async-d",
				new[] { RuntimeTestHelpers.MakeEntry(guid, "hero", "Raw", AssetLinkTags.VFSLink, "hero.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } }))
			{
				runtime.Mount(archive);

				IAsyncAssetRef<byte[]> handle = runtime.AcquireAsync<byte[]>(guid);

				handle.Dispose();

				scheduler.RunAll();
				runtime.TickAsyncCompletions();
				runtime.TickAsyncCompletions();

				IAssetRecord record;
				Assert.IsTrue(runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);
			}
		}

		// ------------------------------------------------------------
		// Faults
		// ------------------------------------------------------------

		[Test]
		public void AcquireAsync_LoadFailure_Faults_RollsBackLease()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(710);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 37);

			_runtime.RegisterDeserializer("boom", new ThrowingDeserializer());

			using (MountPayloadArchive(guid, "hero", "boom", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				Pump(handle, 5000);

				Assert.IsNotNull(handle.Error, "A failing deserializer must fault the handle.");
				Assert.IsFalse(handle.IsCompleted);
				Assert.IsFalse(handle.IsCanceled);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);

				Assert.Throws<InvalidOperationException>(() => handle.Result());

				// Dispose after fault is a no-op, not a second release.
				handle.Dispose();

				Assert.AreEqual(0, record.ActiveReferenceCount);
			}
		}

		[Test]
		public void AcquireAsync_TypeMismatch_FaultsWithMismatch_ReleasesLease()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(711);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 38);

			using (MountPayloadArchive(guid, "hero", "Raw", payload))
			{
				IAsyncAssetRef<string> handle = _runtime.AcquireAsync<string>(guid);

				for (int i = 0; i < 5000; i++)
				{
					_runtime.TickAsyncCompletions();

					if (handle.IsCompleted || handle.IsCanceled || handle.Error != null)
						break;

					Thread.Sleep(1);
				}

				Assert.IsNotNull(handle.Error);
				Assert.IsInstanceOf<AssetTypeMismatchException>(handle.Error);

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
				Assert.IsFalse(record.IsLoaded);
			}
		}

		// ------------------------------------------------------------
		// Result ownership
		// ------------------------------------------------------------

		[Test]
		public void AcquireAsync_ResultTwice_Throws()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(712);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 39);

			using (MountPayloadArchive(guid, "hero", "Raw", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				Pump(handle, 5000);

				IAssetRef<byte[]> first = handle.Result();

				Assert.Throws<InvalidOperationException>(() => handle.Result());

				// Disposing the handle after the transfer must not release the lease.
				handle.Dispose();

				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(1, record.ActiveReferenceCount);
				Assert.IsTrue(record.IsLoaded);

				first.Dispose();

				Assert.AreEqual(0, record.ActiveReferenceCount);
			}
		}

		[Test]
		public void AcquireAsync_RTLink_CompletesOnPump()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(713);
			object instance = new byte[] { 1, 2, 3 };

			Assert.IsTrue(_runtime.RegisterInstance(guid, "live", "Raw", instance));

			IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

			Assert.IsNotNull(handle);

			_runtime.TickAsyncCompletions();

			Assert.IsTrue(handle.IsCompleted, "Error: " + handle.Error);

			using (IAssetRef<byte[]> reference = handle.Result())
			{
				CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, reference.Value);
			}

			Assert.IsTrue(_runtime.UnregisterInstance(guid));
		}

		// ------------------------------------------------------------
		// Pump
		// ------------------------------------------------------------

		[Test]
		public void TickAsyncCompletions_EmptyQueue_ReturnsZero()
		{
			Assert.AreEqual(0, _runtime.TickAsyncCompletions());
		}

		[Test]
		public void TickAsyncCompletions_ProcessesPostedCallbacks()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(714);
			byte[] payload = ArchiveTestHelpers.DeterministicBytes(256, 40);

			using (MountPayloadArchive(guid, "hero", "Raw", payload))
			{
				IAsyncAssetRef<byte[]> handle = _runtime.AcquireAsync<byte[]>(guid);

				int processed = 0;

				for (int i = 0; i < 5000 && !(handle.IsCompleted || handle.Error != null); i++)
				{
					processed += _runtime.TickAsyncCompletions();
					Thread.Sleep(1);
				}

				Assert.IsTrue(handle.IsCompleted);
				Assert.Greater(processed, 0, "The pump must report processed callbacks.");

				handle.Result().Dispose();
			}
		}

		// ------------------------------------------------------------
		// Test doubles
		// ------------------------------------------------------------

		/// <summary>Records the thread its Deserialize ran on; affinity is configurable.</summary>
		private sealed class AffinityDeserializer : IPayloadDeserializer
		{
			private readonly bool _offMainThread;

			public volatile int ThreadId;

			public AffinityDeserializer(bool offMainThread)
			{
				_offMainThread = offMainThread;
			}

			public bool CanDeserializeOffMainThread
			{
				get { return _offMainThread; }
			}

			public object Deserialize(Stream payload, string typeTag)
			{
				ThreadId = Thread.CurrentThread.ManagedThreadId;

				using (MemoryStream copy = new MemoryStream())
				{
					payload.CopyTo(copy);
					return copy.ToArray();
				}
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
				throw new InvalidOperationException("Simulated async deserialization failure.");
			}
		}

		/// <summary>Fully deterministic scheduler: runs queued work only when told to.</summary>
		private sealed class ManualWorkScheduler : IWorkScheduler
		{
			private readonly List<Action> _queued = new List<Action>();

			public int QueuedCount
			{
				get { return _queued.Count; }
			}

			public void Enqueue(Action work)
			{
				_queued.Add(work);
			}

			public void RunAll()
			{
				for (int i = 0; i < _queued.Count; i++)
				{
					_queued[i]();
				}

				_queued.Clear();
			}
		}
	}
}
