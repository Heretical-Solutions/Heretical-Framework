using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// PRIMARY content backend (amendment 08 §1, spec §4.5): cell asset keys
	/// are AP3 guids, loaded through <see cref="IAssetRuntime.AcquireAsync{T}(Guid)"/>
	/// — refcounted leases, background-thread deserialization where the
	/// deserializer allows it, completion marshalled by the runtime's
	/// posted-callback pump (the AP3 host ticks
	/// <c>TickAsyncCompletions</c> per frame; this loader only reads handle
	/// state and never pumps).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Key interpretation: a key that parses as a <see cref="Guid"/> is
	/// acquired by guid; any other key is acquired chainlink-aware by NAME
	/// (<see cref="IAssetRuntime.AcquireAsync{T}(string)"/>). The loader
	/// never parses the key further.
	/// </para>
	/// <para>
	/// Entry roles: <see cref="StreamingAssetRole.Geometry"/> and
	/// <see cref="StreamingAssetRole.Proxy"/> acquire as
	/// <see cref="UnityEngine.GameObject"/> (the AP3 Unity payload
	/// deserializer produces prefab payloads);
	/// <see cref="StreamingAssetRole.Scene"/> entries are SKIPPED with a
	/// loud warning (additive scenes need the AP3 scene deserializer, composed
	/// by the AssetRuntime host); all other roles acquire as
	/// <see cref="object"/>.
	/// </para>
	/// <para>
	/// Multi-cell assets (spec §2.1) are residency-refcounted per KEY: N
	/// cells referencing the same key share ONE acquire; the lease releases
	/// when the last cell referencing it releases. A cell load that faults
	/// rolls back the leases it had already taken (its slots' shared
	/// refcounts are decremented and the still-in-flight acquire is
	/// cancelled — cancellation IS release semantics per
	/// <see cref="IAsyncAssetRef{T}"/>).
	/// </para>
	/// <para>
	/// The async API carries no per-call priority;
	/// <see cref="LoadPriority"/> is accepted for interface conformance and
	/// does not influence scheduling (the AP3 work scheduler owns its own
	/// queueing).
	/// </para>
	/// <para>
	/// This backend cannot measure post-load memory:
	/// <see cref="ILoadedContent.MeasuredBytes"/> is always -1.
	/// </para>
	/// </remarks>
	public sealed class AssetRuntimeCellLoader : ICellContentLoader
	{
		/// <summary>
		/// The boxed loaded content: the acquired payload values in asset
		/// order. The owning leases live on the handle; the content reads
		/// their <see cref="IAssetRef{T}.Value"/> lazily at box time.
		/// </summary>
		public sealed class AssetRuntimeLoadedContent : IUnityLoadedContent
		{
			private readonly object[] instances;

			public AssetRuntimeLoadedContent(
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

		/// <summary>
		/// One cell-level payload slot: the shared key slot this cell takes
		/// part in, plus the lease transferred out of the completed async
		/// handle (null until transferred).
		/// </summary>
		private sealed class CellSlot
		{
			public SharedAssetSlot Shared;

			/// <summary>The transferred lease (owned by the cell handle).</summary>
			public IAssetRef<object> Lease;

			/// <summary>True once the slot reached a terminal outcome.</summary>
			public bool Completed;

			/// <summary>True when the slot faulted.</summary>
			public bool Failed;
		}

		/// <summary>
		/// Cross-cell shared slot for one asset key (spec §2.1): the single
		/// in-flight acquire, the refcount of cells holding it, and the
		/// cached completed payload.
		/// </summary>
		private sealed class SharedAssetSlot
		{
			public string Key;

			public StreamingAssetRole Role;

			public IAsyncAssetRef<object> InFlight;

			public int CellReferences;

			public object Payload;
		}

		private sealed class AssetRuntimeHandle : IStreamingHandle
		{
			private readonly AssetRuntimeCellLoader owner;

			private readonly List<CellSlot> slots;

			private LoadState state;

			private AssetRuntimeLoadedContent content;

			private int refCount;

			public AssetRuntimeHandle(
				AssetRuntimeCellLoader owner,
				StreamingCellId cell,
				List<CellSlot> slots)
			{
				this.owner = owner;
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

					if (state != LoadState.Queued && state != LoadState.Loading)
						return 1f;

					if (slots.Count == 0)
						return 1f;

					float sum = 0f;

					for (int i = 0; i < slots.Count; i++)
					{
						CellSlot slot = slots[i];

						if (slot.Completed)
						{
							sum += 1f;
							continue;
						}

						IAsyncAssetRef<object> inFlight = slot.Shared.InFlight;

						sum += inFlight != null ? inFlight.Progress : 0f;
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

				RollbackSlots();
			}

			public void ReleaseOnce()
			{
				if (refCount <= 0)
					return;

				refCount--;

				if (refCount == 0)
				{
					content = null;

					RollbackSlots();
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
					CellSlot slot = slots[i];

					if (slot.Completed)
						continue;

					IAsyncAssetRef<object> inFlight = slot.Shared.InFlight;

					if (inFlight == null)
					{
						// The acquire never started (unresolvable key).
						slot.Completed = true;
						slot.Failed = true;
						anyFailed = true;
						continue;
					}

					if (inFlight.IsCanceled)
					{
						// Cancelled externally (e.g. by another cell sharing
						// the key being cancelled) — treat as failure for
						// THIS cell; our own Cancel path never polls past it.
						slot.Completed = true;
						slot.Failed = true;
						anyFailed = true;
						continue;
					}

					if (inFlight.Error != null)
					{
						slot.Completed = true;
						slot.Failed = true;
						anyFailed = true;
						continue;
					}

					if (!inFlight.IsCompleted)
					{
						allCompleted = false;
						continue;
					}

					// Transfer the lease out of the async handle exactly
					// once; the handle becomes inert afterwards.
					slot.Lease = inFlight.Result();

					slot.Shared.Payload = slot.Lease.Value;

					slot.Shared.InFlight = null;

					slot.Completed = true;
				}

				if (!allCompleted)
					return;

				if (anyFailed)
				{
					state = LoadState.Failed;

					owner.Failures++;

					RollbackSlots();

					return;
				}

				var payloads = new object[slots.Count];

				for (int i = 0; i < slots.Count; i++)
					payloads[i] = slots[i].Shared.Payload;

				content = new AssetRuntimeLoadedContent(Cell, payloads);

				state = LoadState.Ready;

				owner.Completions++;
			}

			/// <summary>
			/// Releases every lease the cell handle took and detaches from
			/// the shared key slots (decrementing their cell refcounts; a
			/// shared slot whose refcount reaches zero while still in flight
			/// cancels its acquire).
			/// </summary>
			private void RollbackSlots()
			{
				for (int i = 0; i < slots.Count; i++)
				{
					CellSlot slot = slots[i];

					slot.Lease?.Dispose();
					slot.Lease = null;

					owner.DetachShared(slot.Shared);
				}
			}
		}

		private readonly IAssetRuntime runtime;

		private readonly Dictionary<string, SharedAssetSlot> sharedByKey =
			new Dictionary<string, SharedAssetSlot>();

		private readonly List<CellSlot> slotScratch = new List<CellSlot>(4);

		/// <summary>Total BeginLoad calls.</summary>
		public int BeginLoadCalls { get; private set; }

		/// <summary>Total Cancel calls.</summary>
		public int CancelCalls { get; private set; }

		/// <summary>Total Release calls.</summary>
		public int ReleaseCalls { get; private set; }

		/// <summary>
		/// Total individual asset acquires (multi-cell assets acquire once).
		/// </summary>
		public int TotalAssetAcquires { get; private set; }

		/// <summary>Total individual asset releases.</summary>
		public int TotalAssetReleases { get; private set; }

		/// <summary>Total handles that reached Ready.</summary>
		public int Completions { get; private set; }

		/// <summary>Total handles that failed.</summary>
		public int Failures { get; private set; }

		public AssetRuntimeCellLoader(IAssetRuntime runtime)
		{
			this.runtime =
				runtime ?? throw new ArgumentNullException(nameof(runtime));
		}

		/// <summary>The runtime this loader acquires from.</summary>
		public IAssetRuntime Runtime => runtime;

		/// <summary>Number of asset keys currently held (shared slots live).</summary>
		public int LiveAssetCount => sharedByKey.Count;

		/// <summary>Current cell refcount of one asset key (0 when not held).</summary>
		public int GetKeyRefCount(string key)
		{
			return sharedByKey.TryGetValue(key, out SharedAssetSlot slot)
				? slot.CellReferences
				: 0;
		}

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
							$"[AssetRuntimeCellLoader] Cell {cell.Id}: skipping scene asset '{entry.Key}' — additive scenes need the AP3 scene deserializer, composed by the AssetRuntime host (skipping, not failing)");

						continue;
					}

					slotScratch.Add(new CellSlot
					{
						Shared = AcquireShared(entry),
					});
				}
			}

			var handle = new AssetRuntimeHandle(
				this,
				cell.Id,
				new List<CellSlot>(slotScratch));

			return handle;
		}

		/// <inheritdoc/>
		public void Cancel(IStreamingHandle handle)
		{
			CancelCalls++;

			if (handle is AssetRuntimeHandle runtimeHandle)
				runtimeHandle.CancelOnce();
		}

		/// <inheritdoc/>
		public void Release(IStreamingHandle handle)
		{
			ReleaseCalls++;

			if (handle is AssetRuntimeHandle runtimeHandle)
				runtimeHandle.ReleaseOnce();
		}

		/// <summary>
		/// Acquires (or refs into) the shared slot for one asset key —
		/// starting the async acquire on first reference.
		/// </summary>
		private SharedAssetSlot AcquireShared(in StreamingAssetEntry entry)
		{
			if (entry.Key == null)
			{
				// Unresolvable: a slot with no in-flight handle polls as
				// failed.
				return new SharedAssetSlot
				{
					Key = null,
					Role = entry.Role,
					InFlight = null,
					CellReferences = 1,
				};
			}

			if (sharedByKey.TryGetValue(entry.Key, out SharedAssetSlot existing))
			{
				existing.CellReferences++;
				return existing;
			}

			IAsyncAssetRef<object> acquire =
				StartAcquire(entry.Key, entry.Role);

			TotalAssetAcquires++;

			var created = new SharedAssetSlot
			{
				Key = entry.Key,
				Role = entry.Role,
				InFlight = acquire,
				CellReferences = 1,
			};

			sharedByKey.Add(entry.Key, created);

			return created;
		}

		private IAsyncAssetRef<object> StartAcquire(
			string key,
			StreamingAssetRole role)
		{
			bool wantsPrefab =
				role == StreamingAssetRole.Geometry
				|| role == StreamingAssetRole.Proxy;

			if (Guid.TryParse(key, out Guid guid))
			{
				return wantsPrefab
					? runtime.AcquireAsync<UnityEngine.GameObject>(guid)
						.AsObjectRef()
					: runtime.AcquireAsync<object>(guid);
			}

			return wantsPrefab
				? runtime.AcquireAsync<UnityEngine.GameObject>(key)
					.AsObjectRef()
				: runtime.AcquireAsync<object>(key);
		}

		/// <summary>
		/// Detaches one cell reference from a shared slot; the last
		/// detachment drops the slot (cancelling a still-in-flight acquire —
		/// cancel = release semantics).
		/// </summary>
		private void DetachShared(SharedAssetSlot slot)
		{
			if (slot == null || slot.Key == null)
				return;

			if (!sharedByKey.TryGetValue(slot.Key, out SharedAssetSlot existing)
				|| !ReferenceEquals(existing, slot))
			{
				return;
			}

			slot.CellReferences--;

			if (slot.CellReferences > 0)
				return;

			sharedByKey.Remove(slot.Key);

			slot.InFlight?.Dispose();

			slot.InFlight = null;

			slot.Payload = null;

			TotalAssetReleases++;
		}
	}

	/// <summary>
	/// Typed → untyped handle adaptation for the AP3 async lease: the
	/// loader acquires prefab payloads as <see cref="UnityEngine.GameObject"/>
	/// but tracks every lease through one untyped channel.
	/// </summary>
	internal static class AsyncAssetRefAdaptation
	{
		/// <summary>
		/// Wraps a typed handle as an untyped one. Cancellation and lease
		/// transfer are forwarded; the transferred lease boxes the payload.
		/// </summary>
		public static IAsyncAssetRef<object> AsObjectRef<T>(
			this IAsyncAssetRef<T> source)
		{
			if (source == null)
				return null;

			if (source is IAsyncAssetRef<object> untyped)
				return untyped;

			return new TypedToObjectAdapter<T>(source);
		}

		private sealed class TypedToObjectAdapter<T> : IAsyncAssetRef<object>
		{
			private readonly IAsyncAssetRef<T> inner;

			public TypedToObjectAdapter(IAsyncAssetRef<T> inner)
			{
				this.inner = inner;
			}

			public Guid Guid => inner.Guid;

			public float Progress => inner.Progress;

			public bool IsCompleted => inner.IsCompleted;

			public bool IsCanceled => inner.IsCanceled;

			public Exception Error => inner.Error;

			public IAssetRef<object> Result()
			{
				IAssetRef<T> lease = inner.Result();

				return lease != null
					? new TypedLeaseToObjectAdapter<T>(lease)
					: null;
			}

			public void Cancel()
			{
				inner.Cancel();
			}

			public void Dispose()
			{
				inner.Dispose();
			}
		}

		private sealed class TypedLeaseToObjectAdapter<T> : IAssetRef<object>
		{
			private readonly IAssetRef<T> inner;

			public TypedLeaseToObjectAdapter(IAssetRef<T> inner)
			{
				this.inner = inner;
			}

			public Guid Guid => inner.Guid;

			public bool IsValid => inner.IsValid;

			public object Value => inner.Value;

			public void Dispose()
			{
				inner.Dispose();
			}
		}
	}
}
