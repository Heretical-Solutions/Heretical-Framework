using System;
using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Direct-prefab backend (spec §4.5 — the simplest one, and the sample
	/// driver): loads cell content by looking the cell's prefab-keyed
	/// <see cref="StreamingAssetEntry"/>s up in a
	/// <see cref="StreamingPrefabRegistry"/> and boxing the prefab
	/// references directly. Everything completes synchronously inside
	/// <see cref="BeginLoad"/> (bake-time references are already in memory;
	/// nothing is acquired), and handles resolve immediately to
	/// <see cref="LoadState.Ready"/>.
	/// </summary>
	/// <remarks>
	/// Entries with a non-Geometry role or an unresolvable key produce a
	/// loud warning and are SKIPPED — a cell whose prefab is missing loads
	/// with fewer payloads rather than failing the whole stream. This
	/// backend cannot measure post-load memory, so
	/// <see cref="ILoadedContent.MeasuredBytes"/> is always -1 and the
	/// memory governor falls back to manifest estimates (spec §4.6).
	/// </remarks>
	public sealed class DirectPrefabCellLoader : ICellContentLoader
	{
		/// <summary>
		/// The boxed loaded content: the resolved prefab references in asset
		/// order.
		/// </summary>
		public sealed class DirectPrefabLoadedContent : IUnityLoadedContent
		{
			private readonly object[] instances;

			public DirectPrefabLoadedContent(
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
		/// Synchronously-completed handle.
		/// </summary>
		public sealed class DirectPrefabHandle : IStreamingHandle
		{
			private readonly IUnityLoadedContent content;

			private int refCount;

			internal DirectPrefabHandle(
				StreamingCellId cell,
				IUnityLoadedContent content)
			{
				Cell = cell;
				this.content = content;
				refCount = 1;
			}

			/// <inheritdoc/>
			public StreamingCellId Cell { get; }

			/// <inheritdoc/>
			public LoadState State => LoadState.Ready;

			/// <inheritdoc/>
			public float Progress => 1f;

			/// <summary>Current reference count (starts at 1 per BeginLoad).</summary>
			public int RefCount => refCount;

			/// <inheritdoc/>
			public bool TryGetResult(out ILoadedContent result)
			{
				result = content;
				return content != null;
			}

			internal void ReleaseOnce()
			{
				if (refCount > 0)
					refCount--;
			}
		}

		private readonly StreamingPrefabRegistry registry;

		private readonly List<object> payloadScratch = new List<object>(8);

		/// <summary>Total BeginLoad calls.</summary>
		public int BeginLoadCalls { get; private set; }

		/// <summary>Total Cancel calls.</summary>
		public int CancelCalls { get; private set; }

		/// <summary>Total Release calls.</summary>
		public int ReleaseCalls { get; private set; }

		/// <summary>Asset entries skipped as unresolvable.</summary>
		public int UnresolvedCount { get; private set; }

		public DirectPrefabCellLoader(StreamingPrefabRegistry registry)
		{
			this.registry =
				registry ?? throw new ArgumentNullException(nameof(registry));
		}

		/// <inheritdoc/>
		public IStreamingHandle BeginLoad(
			in StreamingCellDescriptor cell,
			LoadPriority priority)
		{
			BeginLoadCalls++;

			payloadScratch.Clear();

			StreamingAssetEntry[] assets = cell.Assets;

			if (assets != null)
			{
				for (int i = 0; i < assets.Length; i++)
				{
					StreamingAssetEntry entry = assets[i];

					if (entry.Role != StreamingAssetRole.Geometry
						&& entry.Role != StreamingAssetRole.Proxy)
					{
						UnityEngine.Debug.LogWarning(
							$"[DirectPrefabCellLoader] Cell {cell.Id}: skipping asset '{entry.Key}' — role {entry.Role} is not supported by the direct-prefab backend (skipping, not failing)");

						continue;
					}

					if (!registry.TryResolve(entry.Key, out GameObject prefab))
					{
						UnresolvedCount++;

						UnityEngine.Debug.LogWarning(
							$"[DirectPrefabCellLoader] Cell {cell.Id}: asset key '{entry.Key}' is not registered in '{registry.name}' (skipping, not failing)");

						continue;
					}

					payloadScratch.Add(prefab);
				}
			}

			var content = new DirectPrefabLoadedContent(
				cell.Id,
				payloadScratch.ToArray());

			return new DirectPrefabHandle(cell.Id, content);
		}

		/// <inheritdoc/>
		public void Cancel(IStreamingHandle handle)
		{
			CancelCalls++;

			// Synchronous completion means nothing is ever in flight; the
			// call is honored as a safe no-op (handles are idempotent).
		}

		/// <inheritdoc/>
		public void Release(IStreamingHandle handle)
		{
			ReleaseCalls++;

			if (handle is DirectPrefabHandle direct)
				direct.ReleaseOnce();
		}
	}
}
