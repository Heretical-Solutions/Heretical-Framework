using System;
using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// <see cref="Resources"/>-folder backend (spec §4.5): cell asset keys
	/// are Resources paths, loaded through
	/// <see cref="Resources.LoadAsync(string)"/>. One cell's payloads load
	/// in parallel; the handle completes when every request completes and
	/// reports the AVERAGE of its requests' progress.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Entry roles: <see cref="StreamingAssetRole.Geometry"/> and
	/// <see cref="StreamingAssetRole.Proxy"/> load as
	/// <see cref="GameObject"/> prefabs; <see cref="StreamingAssetRole.Scene"/>
	/// entries are SKIPPED (additive scenes live outside Resources — they
	/// need the scene API and a build index, which Stage 8 does not own);
	/// other roles load as untyped <see cref="UnityEngine.Object"/>.
	/// </para>
	/// <para>
	/// Failure policy: any request whose result comes back null (missing
	/// path) fails the WHOLE cell load (<see cref="LoadState.Failed"/>);
	/// an entry that was cancelled keeps the cell <see cref="LoadState.Cancelled"/>.
	/// </para>
	/// <para>
	/// Cancellation/release are idempotent and safe in every state. A
	/// released handle drops its payload references; actual unloading of
	/// the underlying assets belongs to
	/// <see cref="Resources.UnloadUnusedAssets"/> and is intentionally not
	/// driven per-cell (callers run it on their own cadence).
	/// </para>
	/// <para>
	/// This backend cannot measure post-load memory:
	/// <see cref="ILoadedContent.MeasuredBytes"/> is always -1.
	/// </para>
	/// </remarks>
	public sealed class ResourcesCellLoader : ICellContentLoader
	{
		/// <summary>
		/// The boxed loaded content: the loaded payload objects in asset
		/// order.
		/// </summary>
		public sealed class ResourcesLoadedContent : IUnityLoadedContent
		{
			private readonly object[] instances;

			public ResourcesLoadedContent(
				StreamingCellId cell,
				object[] instances)
			{
				Cell = cell;
				this.instances = instances ?? new object[0];
			}

			/// <inheritdoc/>
			public StreamingCellId Cell { get; }

			/// <inheritdoc/>
			public IReadOnlyList<object> Instances => instances;

			/// <inheritdoc/>
			public long MeasuredBytes => -1;
		}

		private sealed class EntrySlot
		{
			public StreamingAssetRole Role;

			public ResourceRequest Request;

			public object Result;

			public bool Completed;

			public bool Failed;
		}

		private sealed class ResourcesHandle : IStreamingHandle
		{
			private readonly List<EntrySlot> slots;

			private LoadState state;

			private ResourcesLoadedContent content;

			private int refCount;

			public ResourcesHandle(StreamingCellId cell, List<EntrySlot> slots)
			{
				Cell = cell;
				this.slots = slots;

				state = LoadState.Queued;
				refCount = 1;
			}

			public StreamingCellId Cell { get; }

			public LoadState State
			{
				get
				{
					Poll();
					return state;
				}
			}

			public float Progress
			{
				get
				{
					Poll();

					if (state == LoadState.Ready
						|| state == LoadState.Failed
						|| state == LoadState.Cancelled)
					{
						return 1f;
					}

					if (slots.Count == 0)
						return 1f;

					float sum = 0f;

					for (int i = 0; i < slots.Count; i++)
					{
						EntrySlot slot = slots[i];

						sum +=
							slot.Completed
								? 1f
								: slot.Request != null ? slot.Request.progress : 0f;
					}

					return sum / slots.Count;
				}
			}

			public int RefCount => refCount;

			public bool TryGetResult(out ILoadedContent result)
			{
				Poll();

				if (state == LoadState.Ready && content != null)
				{
					result = content;
					return true;
				}

				result = null;
				return false;
			}

			public void CancelOnce()
			{
				if (state != LoadState.Queued && state != LoadState.Loading)
					return;

				state = LoadState.Cancelled;

				content = null;

				// Outstanding ResourceRequests cannot be aborted in modern
				// Unity; they complete on their own and their payloads are
				// dropped unreferenced.
				for (int i = 0; i < slots.Count; i++)
					slots[i].Request = null;
			}

			public void ReleaseOnce()
			{
				if (refCount <= 0)
					return;

				refCount--;

				if (refCount == 0)
				{
					// Drop the payload references; actual asset unloading is
					// Resources.UnloadUnusedAssets' business, driven by the
					// caller on its own cadence (documented on the loader).
					content = null;

					for (int i = 0; i < slots.Count; i++)
					{
						slots[i].Result = null;
						slots[i].Request = null;
					}
				}
			}

			private void Poll()
			{
				if (state != LoadState.Queued && state != LoadState.Loading)
					return;

				state = LoadState.Loading;

				bool allCompleted = true;

				bool anyFailed = false;

				for (int i = 0; i < slots.Count; i++)
				{
					EntrySlot slot = slots[i];

					if (slot.Completed)
						continue;

					if (slot.Request == null || !slot.Request.isDone)
					{
						allCompleted = false;
						continue;
					}

					slot.Completed = true;

					slot.Result = slot.Request.asset;

					if (slot.Result == null)
					{
						slot.Failed = true;
						anyFailed = true;
					}
				}

				if (!allCompleted)
					return;

				if (anyFailed)
				{
					state = LoadState.Failed;
					content = null;
					return;
				}

				var payloads = new object[slots.Count];

				for (int i = 0; i < slots.Count; i++)
					payloads[i] = slots[i].Result;

				content = new ResourcesLoadedContent(Cell, payloads);

				state = LoadState.Ready;
			}
		}

		private readonly List<EntrySlot> slotScratch = new List<EntrySlot>(4);

		/// <summary>Total BeginLoad calls.</summary>
		public int BeginLoadCalls { get; private set; }

		/// <summary>Total Cancel calls.</summary>
		public int CancelCalls { get; private set; }

		/// <summary>Total Release calls.</summary>
		public int ReleaseCalls { get; private set; }

		/// <inheritdoc/>
		public IStreamingHandle BeginLoad(
			in StreamingCellDescriptor cell,
			LoadPriority priority)
		{
			BeginLoadCalls++;

			slotScratch.Clear();

			StreamingAssetEntry[] assets = cell.Assets;

			if (assets != null)
			{
				for (int i = 0; i < assets.Length; i++)
				{
					StreamingAssetEntry entry = assets[i];

					if (entry.Role == StreamingAssetRole.Scene)
					{
						UnityEngine.Debug.LogWarning(
							$"[ResourcesCellLoader] Cell {cell.Id}: skipping scene asset '{entry.Key}' — additive scenes do not load through Resources (skipping, not failing)");

						continue;
					}

					var slot = new EntrySlot { Role = entry.Role };

					if (entry.Key == null)
					{
						slot.Completed = true;
						slot.Failed = true;
					}
					else if (entry.Role == StreamingAssetRole.Geometry
						|| entry.Role == StreamingAssetRole.Proxy)
					{
						slot.Request = Resources.LoadAsync<GameObject>(entry.Key);
					}
					else
					{
						slot.Request = Resources.LoadAsync(entry.Key);
					}

					slotScratch.Add(slot);
				}
			}

			return new ResourcesHandle(
				cell.Id,
				new List<EntrySlot>(slotScratch));
		}

		/// <inheritdoc/>
		public void Cancel(IStreamingHandle handle)
		{
			CancelCalls++;

			if (handle is ResourcesHandle resources)
				resources.CancelOnce();
		}

		/// <inheritdoc/>
		public void Release(IStreamingHandle handle)
		{
			ReleaseCalls++;

			if (handle is ResourcesHandle resources)
				resources.ReleaseOnce();
		}
	}
}
