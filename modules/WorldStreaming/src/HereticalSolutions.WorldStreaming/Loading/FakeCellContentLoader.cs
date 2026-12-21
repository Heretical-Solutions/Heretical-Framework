using System;
using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Completion behavior of <see cref="FakeCellContentLoader"/> handles.
	/// </summary>
	public enum FakeLoaderCompletionMode
	{
		/// <summary>Handles complete immediately inside BeginLoad (synchronous).</summary>
		AutoComplete = 0,

		/// <summary>
		/// Handles stay in-flight until <see cref="FakeCellContentLoader.CompleteAll"/>
		/// (or are cancelled) — exercises the in-flight budget and
		/// cancellation paths.
		/// </summary>
		Manual = 1,
	}

	/// <summary>
	/// In-memory fake <see cref="ICellContentLoader"/> for POCO stages 0–7
	/// (per amendment 08: the real backends land with AP3 Stage 3+; the
	/// streaming logic is developed against this fake). Content is an
	/// opaque box of asset keys.
	/// </summary>
	/// <remarks>
	/// Multi-cell assets (spec §2.1) are residency-refcounted per asset
	/// key: loading the same key through N cells performs ONE acquire; the
	/// asset unloads when the last cell referencing it releases. Cancellation
	/// and release are idempotent and safe in every state.
	/// </remarks>
	public sealed class FakeCellContentLoader : ICellContentLoader
	{
		/// <summary>
		/// Opaque loaded content: the cell id and its asset keys.
		/// </summary>
		public sealed class FakeLoadedContent : ILoadedContent
		{
			private readonly IReadOnlyList<string> assetKeys;

			public FakeLoadedContent(
				StreamingCellId cell,
				IReadOnlyList<string> assetKeys,
				long measuredBytes)
			{
				Cell = cell;
				this.assetKeys = assetKeys;
				MeasuredBytes = measuredBytes;
			}

			/// <inheritdoc/>
			public StreamingCellId Cell { get; }

			/// <summary>Asset keys the content holds (acquired once per key).</summary>
			public IReadOnlyList<string> AssetKeys => assetKeys;

			/// <inheritdoc/>
			public long MeasuredBytes { get; }
		}

		/// <summary>
		/// Counting handle: refcounted, idempotent cancel/release.
		/// </summary>
		public sealed class CountingStreamingHandle : IStreamingHandle
		{
			private readonly FakeCellContentLoader owner;

			private LoadState state;

			private FakeLoadedContent content;

			internal CountingStreamingHandle(
				FakeCellContentLoader owner,
				StreamingCellId cell)
			{
				this.owner = owner;

				Cell = cell;

				state = LoadState.Queued;

				RefCount = 1;
			}

			/// <inheritdoc/>
			public StreamingCellId Cell { get; }

			/// <inheritdoc/>
			public LoadState State => state;

			/// <inheritdoc/>
			public float Progress =>
				state == LoadState.Ready ? 1f
				: state == LoadState.Loading ? 0.5f
				: 0f;

			/// <summary>Current reference count (starts at 1 per BeginLoad).</summary>
			public int RefCount { get; private set; }

			internal FakeLoadedContent Content => content;

			/// <inheritdoc/>
			public bool TryGetResult(out ILoadedContent result)
			{
				if (state == LoadState.Ready && content != null)
				{
					result = content;
					return true;
				}

				result = null;
				return false;
			}

			internal void MarkLoading()
			{
				if (state == LoadState.Queued)
					state = LoadState.Loading;
			}

			internal void Complete(FakeLoadedContent loaded)
			{
				if (state != LoadState.Queued && state != LoadState.Loading)
					return;

				content = loaded;

				state = LoadState.Ready;
			}

			internal void Fail()
			{
				if (state != LoadState.Queued && state != LoadState.Loading)
					return;

				state = LoadState.Failed;
			}

			internal void CancelOnce()
			{
				if (state == LoadState.Cancelled)
					return;

				state = LoadState.Cancelled;
			}

			internal int ReleaseOnce()
			{
				if (RefCount > 0)
					RefCount--;

				return RefCount;
			}
		}

		private sealed class AssetSlot
		{
			public int CellReferences;

			public int AcquireCount;

			public int ReleaseCount;
		}

		private readonly Dictionary<string, AssetSlot> assets =
			new Dictionary<string, AssetSlot>();

		private readonly Dictionary<int, CountingStreamingHandle> handlesByCell =
			new Dictionary<int, CountingStreamingHandle>();

		private readonly List<CountingStreamingHandle> pending =
			new List<CountingStreamingHandle>();

		private readonly List<CountingStreamingHandle> completedScratch =
			new List<CountingStreamingHandle>();

		private readonly HashSet<int> failingCells = new HashSet<int>();

		private readonly Dictionary<int, StreamingCellDescriptor> registeredDescriptors =
			new Dictionary<int, StreamingCellDescriptor>();

		private readonly Dictionary<int, long> measuredBytesByCell =
			new Dictionary<int, long>();

		/// <summary>
		/// Sets the measured post-load cost the fake reports for a cell
		/// (Stage 6 estimate-refinement fixtures; -1 = cannot measure).
		/// </summary>
		public void SetMeasuredBytes(StreamingCellId cell, long bytes)
		{
			measuredBytesByCell[cell.Ordinal] = bytes;
		}

		/// <summary>How handles complete.</summary>
		public FakeLoaderCompletionMode CompletionMode { get; set; }

		/// <summary>Total BeginLoad calls.</summary>
		public int BeginLoadCalls { get; private set; }

		/// <summary>Total Cancel calls.</summary>
		public int CancelCalls { get; private set; }

		/// <summary>Total Release calls.</summary>
		public int ReleaseCalls { get; private set; }

		/// <summary>Total handles that reached Ready.</summary>
		public int Completions { get; private set; }

		/// <summary>Total individual asset acquires (multi-cell assets acquire once).</summary>
		public int TotalAssetAcquires { get; private set; }

		/// <summary>Total individual asset releases.</summary>
		public int TotalAssetReleases { get; private set; }

		/// <summary>Number of asset keys currently held.</summary>
		public int LiveAssetCount => assets.Count;

		/// <summary>Number of handles in flight (Queued/Loading, not cancelled).</summary>
		public int PendingCount => pending.Count;

		/// <summary>Marks a cell to fail its load once completed.</summary>
		public void FailNextLoadFor(StreamingCellId cell)
		{
			failingCells.Add(cell.Ordinal);
		}

		/// <summary>Current refcount of one asset key (0 when not held).</summary>
		public int GetAssetRefCount(string key)
		{
			return assets.TryGetValue(key, out AssetSlot slot) ? slot.CellReferences : 0;
		}

		/// <summary>How often the asset key was acquired.</summary>
		public int GetAssetAcquireCount(string key)
		{
			return assets.TryGetValue(key, out AssetSlot slot) ? slot.AcquireCount : 0;
		}

		/// <inheritdoc/>
		public IStreamingHandle BeginLoad(in StreamingCellDescriptor cell, LoadPriority priority)
		{
			BeginLoadCalls++;

			registeredDescriptors[cell.Id.Ordinal] = cell;

			var handle = new CountingStreamingHandle(this, cell.Id);

			handlesByCell[cell.Id.Ordinal] = handle;

			pending.Add(handle);

			if (CompletionMode == FakeLoaderCompletionMode.AutoComplete)
			{
				Complete(handle, cell);

				registeredDescriptors.Remove(cell.Id.Ordinal);
			}

			return handle;
		}

		/// <summary>
		/// Completes every in-flight handle (Manual mode).
		/// </summary>
		public void CompleteAll()
		{
			completedScratch.Clear();

			for (int i = 0; i < pending.Count; i++)
				completedScratch.Add(pending[i]);

			for (int i = 0; i < completedScratch.Count; i++)
			{
				CountingStreamingHandle handle = completedScratch[i];

				if (handle.State != LoadState.Queued && handle.State != LoadState.Loading)
					continue;

				// Descriptors are captured at BeginLoad.
				if (registeredDescriptors.TryGetValue(handle.Cell.Ordinal, out StreamingCellDescriptor descriptor))
				{
					Complete(handle, descriptor);

					registeredDescriptors.Remove(handle.Cell.Ordinal);
				}
			}

			pending.RemoveAll(IsNotInFlight);
		}

		/// <summary>
		/// Completes one in-flight handle (Manual mode); a safe no-op for
		/// handles in any terminal state. <see cref="SimulatedAsyncCellLoader"/>
		/// pumps latencies through this.
		/// </summary>
		public void Complete(IStreamingHandle handle)
		{
			if (handle is CountingStreamingHandle counting
				&& (counting.State == LoadState.Queued || counting.State == LoadState.Loading)
				&& registeredDescriptors.TryGetValue(counting.Cell.Ordinal, out StreamingCellDescriptor descriptor))
			{
				Complete(counting, in descriptor);

				registeredDescriptors.Remove(counting.Cell.Ordinal);
			}
		}

		/// <inheritdoc/>
		public void Cancel(IStreamingHandle handle)
		{
			CancelCalls++;

			if (handle is CountingStreamingHandle counting)
			{
				bool wasInFlight =
					counting.State == LoadState.Queued
					|| counting.State == LoadState.Loading;

				counting.CancelOnce();

				if (wasInFlight)
					pending.Remove(counting);
			}
		}

		/// <inheritdoc/>
		public void Release(IStreamingHandle handle)
		{
			ReleaseCalls++;

			if (handle is CountingStreamingHandle counting)
			{
				if (counting.ReleaseOnce() > 0)
					return;

				FakeLoadedContent content = counting.Content;

				if (content != null)
				{
					IReadOnlyList<string> keys = content.AssetKeys;

					for (int i = 0; i < keys.Count; i++)
						ReleaseAsset(keys[i]);
				}
			}
		}

		private void Complete(CountingStreamingHandle handle, in StreamingCellDescriptor cell)
		{
			StreamingAssetEntry[] entries = cell.Assets ?? Array.Empty<StreamingAssetEntry>();

			var keys = new List<string>(entries.Length);

			for (int i = 0; i < entries.Length; i++)
			{
				string key = entries[i].Key;

				if (key == null)
					continue;

				keys.Add(key);

				AcquireAsset(key);
			}

			if (failingCells.Remove(cell.Id.Ordinal))
			{
				for (int i = 0; i < keys.Count; i++)
					ReleaseAsset(keys[i]);

				handle.Fail();

				pending.Remove(handle);

				return;
			}

			// Measured-delta hook (decision Q4/R2): the fake reports the
			// configured measured cost, or -1 when it cannot measure.
			long measuredBytes =
				measuredBytesByCell.TryGetValue(cell.Id.Ordinal, out long measured)
					? measured
					: -1;

			handle.Complete(new FakeLoadedContent(cell.Id, keys, measuredBytes));

			Completions++;

			pending.Remove(handle);
		}

		private void AcquireAsset(string key)
		{
			if (!assets.TryGetValue(key, out AssetSlot slot))
			{
				slot = new AssetSlot();

				assets.Add(key, slot);
			}

			slot.CellReferences++;

			if (slot.CellReferences == 1)
			{
				slot.AcquireCount++;

				TotalAssetAcquires++;
			}
		}

		private void ReleaseAsset(string key)
		{
			if (!assets.TryGetValue(key, out AssetSlot slot))
				return;

			slot.CellReferences--;

			if (slot.CellReferences == 0)
			{
				slot.ReleaseCount++;

				TotalAssetReleases++;

				assets.Remove(key);
			}
		}

		private static bool IsNotInFlight(CountingStreamingHandle handle)
		{
			return handle.State != LoadState.Queued && handle.State != LoadState.Loading;
		}
	}
}
