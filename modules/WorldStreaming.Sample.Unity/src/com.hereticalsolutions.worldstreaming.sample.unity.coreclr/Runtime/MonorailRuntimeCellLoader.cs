using System;
using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.AssetPipeline;

using HereticalSolutions.WorldStreaming;
using HereticalSolutions.WorldStreaming.Unity;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// AP3-backed <see cref="ICellContentLoader"/> for the monorail sample
	/// (spec §4.5 backend over <see cref="IAssetRuntime"/>): resolves each
	/// cell entry's guid key to the baked vertex-colored <see cref="Mesh"/>
	/// product, completing synchronously inside <see cref="BeginLoad"/>
	/// (archive payloads are small; ranged reads + DTO deserialization +
	/// mesh materialization all happen on the ticking thread).
	/// </summary>
	/// <remarks>
	/// Payload leases are REFCOUNTED PER CONTENT KEY across cells: a
	/// multi-cell landmark's mesh is acquired once no matter how many of
	/// its overlapped cells are resident (spec §2.1 residency refcounting).
	/// Releasing the last resident cell of a key disposes the lease, which
	/// drops the runtime's payload refcount to zero and unloads the mesh.
	///
	/// <para>The produced content is a <see cref="MonorailCellContent"/>
	/// whose <c>Entries</c>/<see cref="IUnityLoadedContent.Instances"/>
	/// arrays are parallel to the cell descriptor's asset array — the
	/// presenter pairs them 1:1 (skipping nulls for unresolvable keys,
	/// which are loud but non-fatal, matching the direct-prefab backend's
	/// contract).</para>
	/// </remarks>
	public sealed class MonorailRuntimeCellLoader : ICellContentLoader
	{
		/// <summary>
		/// The loaded cell content: parallel (entry, payload) arrays.
		/// </summary>
		public sealed class MonorailCellContent : IUnityLoadedContent
		{
			public MonorailCellContent(
				StreamingCellId cell,
				StreamingAssetEntry[] entries,
				object[] instances,
				long measuredBytes)
			{
				Cell = cell;
				Entries = entries ?? new StreamingAssetEntry[0];
				Instances = instances ?? new object[0];
				MeasuredBytes = measuredBytes;
			}

			/// <inheritdoc/>
			public StreamingCellId Cell { get; }

			/// <summary>Cell asset entries (parallel to <see cref="Instances"/>).</summary>
			public StreamingAssetEntry[] Entries { get; }

			/// <inheritdoc/>
			public IReadOnlyList<object> Instances { get; }

			/// <inheritdoc/>
			public long MeasuredBytes { get; }
		}

		private sealed class SyncHandle : IStreamingHandle
		{
			private readonly MonorailCellContent content;

			private int refCount;

			public SyncHandle(StreamingCellId cell, MonorailCellContent content)
			{
				Cell = cell;
				this.content = content;
				refCount = 1;
			}

			public StreamingCellId Cell { get; }

			public LoadState State
			{
				get { return LoadState.Ready; }
			}

			public float Progress
			{
				get { return 1f; }
			}

			public int RefCount
			{
				get { return refCount; }
			}

			public bool TryGetResult(out ILoadedContent result)
			{
				result = content;
				return content != null;
			}

			public void ReleaseOnce()
			{
				if (refCount > 0)
					refCount--;
			}
		}

		private sealed class PayloadSlot
		{
			public IAssetRef<Mesh> Lease;

			public int RefCount;
		}

		private readonly IAssetRuntime runtime;

		private readonly Dictionary<string, PayloadSlot> payloads =
			new Dictionary<string, PayloadSlot>(StringComparer.Ordinal);

		private readonly List<StreamingAssetEntry> entryScratch =
			new List<StreamingAssetEntry>(16);

		private readonly List<object> instanceScratch =
			new List<object>(16);

		public MonorailRuntimeCellLoader(IAssetRuntime runtime)
		{
			this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
		}

		/// <summary>Total BeginLoad calls.</summary>
		public int BeginLoadCalls { get; private set; }

		/// <summary>Total Release calls.</summary>
		public int ReleaseCalls { get; private set; }

		/// <summary>Entries skipped as unresolvable (bad key, mount missing).</summary>
		public int UnresolvedCount { get; private set; }

		/// <summary>Live payload leases (one per distinct content key).</summary>
		public int LivePayloadCount
		{
			get { return payloads.Count; }
		}

		/// <inheritdoc/>
		public IStreamingHandle BeginLoad(
			in StreamingCellDescriptor cell,
			LoadPriority priority)
		{
			BeginLoadCalls++;

			entryScratch.Clear();
			instanceScratch.Clear();

			StreamingAssetEntry[] assets = cell.Assets;

			if (assets != null)
			{
				for (int i = 0; i < assets.Length; i++)
				{
					StreamingAssetEntry entry = assets[i];

					if (entry.Role != StreamingAssetRole.Geometry
						&& entry.Role != StreamingAssetRole.Proxy)
					{
						continue;
					}

					Mesh mesh = AcquirePayload(entry.Key);

					if (mesh == null)
					{
						UnresolvedCount++;

						Debug.LogWarning(
							"[MonorailRuntimeCellLoader] Cell " + cell.Id
							+ ": asset key '" + entry.Key + "' could not be resolved to a mesh (skipping, not failing)");
					}

					entryScratch.Add(entry);
					instanceScratch.Add(mesh);
				}
			}

			long measured = 0;

			for (int i = 0; i < instanceScratch.Count; i++)
			{
				Mesh mesh = instanceScratch[i] as Mesh;

				if (mesh == null)
					continue;

				// Vertex+index footprint of the materialized mesh (positions,
				// normals, colors ≈ 44 B/vertex; 4 B/index).
				long indexCount = 0;

				for (int sub = 0; sub < mesh.subMeshCount; sub++)
					indexCount += (long)mesh.GetIndexCount(sub);

				measured += mesh.vertexCount * 44L + indexCount * 4L;
			}

			var content = new MonorailCellContent(
				cell.Id,
				entryScratch.ToArray(),
				instanceScratch.ToArray(),
				measured);

			return new SyncHandle(cell.Id, content);
		}

		/// <inheritdoc/>
		public void Cancel(IStreamingHandle handle)
		{
			// Synchronous completion means nothing is ever in flight; the
			// call is honored as a safe no-op (handles are idempotent).
		}

		/// <inheritdoc/>
		public void Release(IStreamingHandle handle)
		{
			ReleaseCalls++;

			SyncHandle sync = handle as SyncHandle;

			if (sync == null)
				return;

			sync.ReleaseOnce();

			MonorailCellContent content;

			if (!sync.TryGetResult(out ILoadedContent loaded)
				|| (content = loaded as MonorailCellContent) == null)
			{
				return;
			}

			StreamingAssetEntry[] entries = content.Entries;

			for (int i = 0; i < entries.Length; i++)
				ReleasePayload(entries[i].Key);
		}

		private Mesh AcquirePayload(string key)
		{
			PayloadSlot slot;

			if (payloads.TryGetValue(key, out slot))
			{
				slot.RefCount++;

				return slot.Lease != null && slot.Lease.IsValid
					? slot.Lease.Value
					: null;
			}

			if (!Guid.TryParse(key, out Guid guid))
				return null;

			IAssetRef<Mesh> lease;

			try
			{
				lease = runtime.Acquire<Mesh>(guid);
			}
			catch (Exception exception)
			{
				Debug.LogWarning(
					"[MonorailRuntimeCellLoader] Acquire of '" + key + "' failed: " + exception.Message);

				return null;
			}

			if (lease == null)
				return null;

			payloads.Add(
				key,
				new PayloadSlot
				{
					Lease = lease,
					RefCount = 1,
				});

			return lease.Value;
		}

		private void ReleasePayload(string key)
		{
			PayloadSlot slot;

			if (!payloads.TryGetValue(key, out slot))
				return;

			slot.RefCount--;

			if (slot.RefCount > 0)
				return;

			slot.Lease?.Dispose();

			payloads.Remove(key);
		}
	}
}
