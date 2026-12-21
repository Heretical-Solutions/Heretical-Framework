using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.AssetPipeline;
using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Tests
{
	/// <summary>
	/// EditMode tests for <see cref="AssetRuntimeCellLoader"/>: handle
	/// normalization to <see cref="IStreamingHandle"/>, multi-cell shared
	/// acquires (spec §2.1), cancellation/release idempotence and fault
	/// rollback. Engine-free — runs against the fake
	/// <see cref="IAssetRuntime"/>.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeCellLoaderTests
	{
		private readonly List<UnityEngine.GameObject> trackedPayloads =
			new List<UnityEngine.GameObject>();

		[TearDown]
		public void TearDown()
		{
			// Unity EditMode places constructed GameObjects in the active
			// scene — destroy the fake payloads so tests leave no residue.
			for (int i = 0; i < trackedPayloads.Count; i++)
				if (trackedPayloads[i] != null)
					UnityEngine.Object.DestroyImmediate(trackedPayloads[i]);

			trackedPayloads.Clear();
		}

		private UnityEngine.GameObject Track(UnityEngine.GameObject payload)
		{
			trackedPayloads.Add(payload);
			return payload;
		}

		private static StreamingCellDescriptor MakeCell(
			int ordinal,
			params StreamingAssetEntry[] assets)
		{
			return new StreamingCellDescriptor
			{
				Id = new StreamingCellId(ordinal, $"cell_{ordinal}"),
				ParentId = StreamingCellId.Null,
				LodLevel = 0,
				Bounds = new AABB3(
					System.Numerics.Vector3.Zero,
					System.Numerics.Vector3.One),
				ScreenErrorMetric = 0f,
				EstimatedBytes = 1024,
				Assets = assets,
				Flags = StreamingCellFlags.None,
			};
		}

		private static StreamingAssetEntry GeometryEntry(
			string key,
			long bytes = 1024)
		{
			return new StreamingAssetEntry(
				key,
				"prefab",
				StreamingAssetRole.Geometry,
				bytes,
				new AABB3(
					System.Numerics.Vector3.Zero,
					System.Numerics.Vector3.One));
		}

		[Test]
		public void BeginLoad_GuidKey_CompletesToReady()
		{
			var runtime = new FakeAssetRuntime();
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid guid = Guid.NewGuid();
			runtime.RegisterAsset(guid, null, Track(new UnityEngine.GameObject()));

			var cell = MakeCell(1, GeometryEntry(guid.ToString("N")));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			Assert.AreEqual(1, loader.BeginLoadCalls);
			Assert.AreEqual(LoadState.Ready, handle.State);
			Assert.AreEqual(1f, handle.Progress);
			Assert.IsTrue(handle.TryGetResult(out ILoadedContent content));
			Assert.AreEqual(cell.Id, content.Cell);
			Assert.AreEqual(1, loader.Completions);
		}

		[Test]
		public void BeginLoad_NameKey_ResolvesChainlinkAware()
		{
			var runtime = new FakeAssetRuntime();
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid guid = Guid.NewGuid();
			runtime.RegisterAsset(guid, "tower_a", Track(new UnityEngine.GameObject()));

			var cell = MakeCell(2, GeometryEntry("tower_a"));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			Assert.AreEqual(LoadState.Ready, handle.State);
			Assert.AreEqual(1, loader.TotalAssetAcquires);
		}

		[Test]
		public void MultiCellAsset_SharedKey_AcquiresOnce()
		{
			var runtime = new FakeAssetRuntime();
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid guid = Guid.NewGuid();
			runtime.RegisterAsset(guid, null, Track(new UnityEngine.GameObject()));

			string key = guid.ToString("N");

			var cellA = MakeCell(3, GeometryEntry(key));
			var cellB = MakeCell(4, GeometryEntry(key));

			IStreamingHandle handleA = loader.BeginLoad(in cellA, LoadPriority.Normal);
			IStreamingHandle handleB = loader.BeginLoad(in cellB, LoadPriority.Normal);

			// One acquire for both cells (spec §2.1).
			Assert.AreEqual(1, loader.TotalAssetAcquires);
			Assert.AreEqual(1, runtime.AcquireAsyncCalls);
			Assert.AreEqual(2, loader.GetKeyRefCount(key));

			// Releasing the first cell keeps the asset alive.
			loader.Release(handleA);
			Assert.AreEqual(1, loader.LiveAssetCount);

			// Releasing the last cell drops the slot.
			loader.Release(handleB);
			Assert.AreEqual(0, loader.LiveAssetCount);
			Assert.AreEqual(1, loader.TotalAssetReleases);
		}

		[Test]
		public void Cancel_InFlight_IsIdempotentAndReleasesSharedSlot()
		{
			var runtime = new FakeAssetRuntime
			{
				Mode = FakeAssetRuntime.CompletionMode.Manual,
			};
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid guid = Guid.NewGuid();
			runtime.RegisterAsset(guid, null, Track(new UnityEngine.GameObject()));

			var cell = MakeCell(5, GeometryEntry(guid.ToString("N")));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			Assert.AreEqual(LoadState.Loading, handle.State);

			loader.Cancel(handle);
			loader.Cancel(handle); // idempotent

			Assert.AreEqual(LoadState.Cancelled, handle.State);
			Assert.AreEqual(0, loader.LiveAssetCount);

			// Release after cancel is safe.
			loader.Release(handle);
		}

		[Test]
		public void FaultedAcquire_FailsLoad_AndRollsBackLeases()
		{
			var runtime = new FakeAssetRuntime
			{
				Mode = FakeAssetRuntime.CompletionMode.Manual,
			};
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid good = Guid.NewGuid();
			Guid bad = Guid.NewGuid();

			runtime.RegisterAsset(good, null, Track(new UnityEngine.GameObject()));
			runtime.RegisterAsset(bad, null, Track(new UnityEngine.GameObject()));
			runtime.FailNextAcquire(bad);

			var cell = MakeCell(
				6,
				GeometryEntry(good.ToString("N")),
				GeometryEntry(bad.ToString("N")));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			runtime.CompleteAll();

			Assert.AreEqual(LoadState.Failed, handle.State);
			Assert.AreEqual(1, loader.Failures);

			// The good slot's lease rolled back with the fault.
			Assert.AreEqual(0, loader.LiveAssetCount);
		}

		[Test]
		public void Release_IsIdempotent()
		{
			var runtime = new FakeAssetRuntime();
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid guid = Guid.NewGuid();
			runtime.RegisterAsset(guid, null, Track(new UnityEngine.GameObject()));

			string key = guid.ToString("N");

			var cell = MakeCell(7, GeometryEntry(key));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			loader.Release(handle);
			loader.Release(handle); // idempotent

			Assert.AreEqual(0, loader.GetKeyRefCount(key));
			Assert.AreEqual(0, loader.LiveAssetCount);
		}

		[Test]
		public void Handle_BoxesUnityContent_AsUnityLoadedContent()
		{
			var runtime = new FakeAssetRuntime();
			var loader = new AssetRuntimeCellLoader(runtime);

			Guid guid = Guid.NewGuid();
			runtime.RegisterAsset(guid, null, Track(new UnityEngine.GameObject()));

			var cell = MakeCell(8, GeometryEntry(guid.ToString("N")));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			Assert.IsTrue(handle.TryGetResult(out ILoadedContent content));

			Assert.IsInstanceOf<IUnityLoadedContent>(content);

			var unityContent = (IUnityLoadedContent)content;

			Assert.AreEqual(1, unityContent.Instances.Count);
			Assert.AreEqual(-1, content.MeasuredBytes);
		}

		[Test]
		public void UnresolvableKey_FailsLoad()
		{
			var runtime = new FakeAssetRuntime();
			var loader = new AssetRuntimeCellLoader(runtime);

			var cell = MakeCell(9, GeometryEntry(null));

			IStreamingHandle handle = loader.BeginLoad(in cell, LoadPriority.Normal);

			// A null key polls as failed (no acquire ever started).
			Assert.AreEqual(LoadState.Failed, handle.State);
			Assert.AreEqual(0, loader.TotalAssetAcquires);
		}
	}
}
