using System;
using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Pooled GameObject presentation adapter (spec §4.5): on
	/// <see cref="Present"/> the cell's content payloads (prefab
	/// <see cref="GameObject"/> references, from any engine-content loader)
	/// are rented from a per-prefab pool at the payload's baked world
	/// placement and activated; on <see cref="Hide"/> they are deactivated
	/// and returned.
	/// </summary>
	/// <remarks>
	/// Payload placement: each content payload is paired by INDEX with the
	/// cell's <see cref="StreamingAssetEntry"/> list (skipping entries the
	/// loader reported as skipped — entries are matched to payloads in
	/// order, so loaders that skip entries must compact their payload
	/// list). The instance spawns at the entry's baked world-bounds center
	/// with identity rotation.
	/// </remarks>
	public sealed class GameObjectInstanceAdapter : IAssetInstanceAdapter
	{
		private sealed class PresentedCell
		{
			public GameObject[] Prefabs;

			public GameObject[] Instances;
		}

		private readonly GameObjectInstancePool pool;

		private readonly Dictionary<int, PresentedCell> presented =
			new Dictionary<int, PresentedCell>();

		public GameObjectInstanceAdapter(GameObjectInstancePool pool)
		{
			this.pool = pool ?? throw new ArgumentNullException(nameof(pool));
		}

		/// <summary>Number of cells currently presented.</summary>
		public int PresentedCount => presented.Count;

		/// <summary>True when the cell is currently presented.</summary>
		public bool IsPresented(StreamingCellId cell)
		{
			return presented.ContainsKey(cell.Ordinal);
		}

		/// <inheritdoc/>
		public void Present(IStreamingCell cell, ILoadedContent content)
		{
			if (!(content is IUnityLoadedContent unityContent))
			{
				UnityEngine.Debug.LogError(
					$"[GameObjectInstanceAdapter] Cell {cell.Id}: content is not an IUnityLoadedContent ({content?.GetType().Name ?? "null"}) — loader/adapter mismatch; presenting nothing");

				return;
			}

			Hide(cell);

			IReadOnlyList<object> payloads = unityContent.Instances;

			StreamingAssetEntry[] entries = cell.Descriptor.Assets
				?? new StreamingAssetEntry[0];

			var prefabs = new List<GameObject>(payloads.Count);
			var positions = new List<Vector3>(payloads.Count);

			int entryIndex = 0;

			for (int i = 0; i < payloads.Count; i++)
			{
				// Advance to the next geometry/proxy entry (the entries the
				// loader produced payloads for).
				while (entryIndex < entries.Length
					&& entries[entryIndex].Role != StreamingAssetRole.Geometry
					&& entries[entryIndex].Role != StreamingAssetRole.Proxy)
				{
					entryIndex++;
				}

				Vector3 position = Vector3.zero;

				if (entryIndex < entries.Length)
				{
					System.Numerics.Vector3 center =
						entries[entryIndex].WorldBounds.Center;

					position = new Vector3(center.X, center.Y, center.Z);

					entryIndex++;
				}

				GameObject prefab =
					UnityStreamingContentExtensions.AsGameObject(payloads[i]);

				if (prefab == null)
				{
					UnityEngine.Debug.LogWarning(
						$"[GameObjectInstanceAdapter] Cell {cell.Id}: payload {i} is not a GameObject ({payloads[i]?.GetType().Name ?? "null"}) — skipping it");

					continue;
				}

				prefabs.Add(prefab);
				positions.Add(position);
			}

			var presentedCell = new PresentedCell
			{
				Prefabs = prefabs.ToArray(),
				Instances = new GameObject[prefabs.Count],
			};

			for (int i = 0; i < prefabs.Count; i++)
			{
				GameObject instance = pool.Rent(
					prefabs[i],
					positions[i],
					Quaternion.identity);

				instance.SetActive(true);

				presentedCell.Instances[i] = instance;
			}

			presented[cell.Id.Ordinal] = presentedCell;
		}

		/// <inheritdoc/>
		public void Hide(IStreamingCell cell)
		{
			if (!presented.TryGetValue(cell.Id.Ordinal, out PresentedCell presentedCell))
				return;

			for (int i = 0; i < presentedCell.Instances.Length; i++)
				pool.Return(presentedCell.Prefabs[i], presentedCell.Instances[i]);

			presented.Remove(cell.Id.Ordinal);
		}

		/// <summary>
		/// Hides every presented cell and destroys idle pooled instances
		/// (composition-root teardown).
		/// </summary>
		public void Shutdown()
		{
			foreach (KeyValuePair<int, PresentedCell> pair in presented)
			{
				PresentedCell presentedCell = pair.Value;

				for (int i = 0; i < presentedCell.Instances.Length; i++)
					pool.Return(presentedCell.Prefabs[i], presentedCell.Instances[i]);
			}

			presented.Clear();

			pool.ClearIdle();
		}
	}
}
