using System;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Additive-scene presentation adapter (spec §4.5): presents a cell's
	/// additive <see cref="Scene"/> payloads by activating their root
	/// GameObjects, and hides them by deactivating the roots. Scene
	/// loading/unloading belongs to the loader (the AP3 scene deserializer
	/// path, composed by the AssetRuntime host); this adapter owns only
	/// activation.
	/// </summary>
	public sealed class AdditiveSceneActivationAdapter : IAssetInstanceAdapter
	{
		private readonly Dictionary<int, List<GameObject>> activatedRoots =
			new Dictionary<int, List<GameObject>>();

		/// <summary>Number of cells currently presented.</summary>
		public int PresentedCount => activatedRoots.Count;

		/// <summary>True when the cell is currently presented.</summary>
		public bool IsPresented(StreamingCellId cell)
		{
			return activatedRoots.ContainsKey(cell.Ordinal);
		}

		/// <inheritdoc/>
		public void Present(IStreamingCell cell, ILoadedContent content)
		{
			if (!(content is IUnityLoadedContent unityContent))
			{
				UnityEngine.Debug.LogError(
					$"[AdditiveSceneActivationAdapter] Cell {cell.Id}: content is not an IUnityLoadedContent ({content?.GetType().Name ?? "null"}) — loader/adapter mismatch; presenting nothing");

				return;
			}

			Hide(cell);

			IReadOnlyList<object> payloads = unityContent.Instances;

			List<GameObject> roots = null;

			for (int i = 0; i < payloads.Count; i++)
			{
				if (!(payloads[i] is Scene scene))
				{
					UnityEngine.Debug.LogWarning(
						$"[AdditiveSceneActivationAdapter] Cell {cell.Id}: payload {i} is not a Scene ({payloads[i]?.GetType().Name ?? "null"}) — skipping it");

					continue;
				}

				if (!scene.IsValid() || !scene.isLoaded)
				{
					UnityEngine.Debug.LogWarning(
						$"[AdditiveSceneActivationAdapter] Cell {cell.Id}: scene payload {i} is not loaded — skipping it");

					continue;
				}

				GameObject[] sceneRoots = scene.GetRootGameObjects();

				for (int r = 0; r < sceneRoots.Length; r++)
				{
					if (roots == null)
						roots = new List<GameObject>();

					sceneRoots[r].SetActive(true);

					roots.Add(sceneRoots[r]);
				}
			}

			if (roots != null)
				activatedRoots[cell.Id.Ordinal] = roots;
		}

		/// <inheritdoc/>
		public void Hide(IStreamingCell cell)
		{
			if (!activatedRoots.TryGetValue(cell.Id.Ordinal, out List<GameObject> roots))
				return;

			for (int i = 0; i < roots.Count; i++)
				if (roots[i] != null)
					roots[i].SetActive(false);

			activatedRoots.Remove(cell.Id.Ordinal);
		}
	}
}
