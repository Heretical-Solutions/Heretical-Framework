using System;
using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// HLOD proxy/geometry presentation over <see cref="LODGroup"/>s
	/// (spec §4.4/§4.5, decision Q3): presents a cell's LODGroup payloads by
	/// enabling them and — when crossfade is preferred — driving the LOD
	/// fade crossfade; the fallback is a hard swap (plain enable/disable).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The crossfade vs. hard-swap STYLE is adapter-level (the
	/// <see cref="HlodTransitionMode"/> only sequences load/unload timing —
	/// children-first already provides the one-pass overlap window a
	/// crossfade needs). Per cell/platform the host resolves the preference
	/// into <see cref="PreferCrossfade"/>; the adapter honours LODGroups
	/// whose <see cref="LODGroup.animateCrossFading"/> is on, and falls
	/// back to hard swapping everything else.
	/// </para>
	/// <para>
	/// Payloads that are not LODGroups (plain GameObjects) are
	/// activated/deactivated directly, so the adapter composes cleanly with
	/// mixed content.
	/// </para>
	/// </remarks>
	public sealed class LodGroupHlodAdapter : IAssetInstanceAdapter
	{
		private readonly Dictionary<int, List<LODGroup>> presentedGroups =
			new Dictionary<int, List<LODGroup>>();

		private readonly Dictionary<int, List<GameObject>> presentedObjects =
			new Dictionary<int, List<GameObject>>();

		private bool preferCrossfade = true;

		/// <summary>
		/// When true (default), presented LODGroups crossfade (LOD fade
		/// crossfade via <see cref="LODGroup.animateCrossFading"/>); when
		/// false, presentation is a hard swap (enable/disable only).
		/// </summary>
		public bool PreferCrossfade
		{
			get => preferCrossfade;
			set => preferCrossfade = value;
		}

		/// <summary>Number of cells currently presented.</summary>
		public int PresentedCount => presentedGroups.Count + presentedObjects.Count;

		/// <summary>True when the cell is currently presented.</summary>
		public bool IsPresented(StreamingCellId cell)
		{
			return presentedGroups.ContainsKey(cell.Ordinal)
				|| presentedObjects.ContainsKey(cell.Ordinal);
		}

		/// <inheritdoc/>
		public void Present(IStreamingCell cell, ILoadedContent content)
		{
			if (!(content is IUnityLoadedContent unityContent))
			{
				UnityEngine.Debug.LogError(
					$"[LodGroupHlodAdapter] Cell {cell.Id}: content is not an IUnityLoadedContent ({content?.GetType().Name ?? "null"}) — loader/adapter mismatch; presenting nothing");

				return;
			}

			Hide(cell);

			IReadOnlyList<object> payloads = unityContent.Instances;

			List<LODGroup> groups = null;
			List<GameObject> objects = null;

			for (int i = 0; i < payloads.Count; i++)
			{
				object payload = payloads[i];

				LODGroup group = payload as LODGroup;

				if (group == null)
				{
					GameObject go =
						UnityStreamingContentExtensions.AsGameObject(payload);

					if (go != null)
						group = go.GetComponent<LODGroup>();

					if (group == null && go != null)
					{
						if (objects == null)
							objects = new List<GameObject>();

						objects.Add(go);
						continue;
					}
				}

				if (group == null)
				{
					UnityEngine.Debug.LogWarning(
						$"[LodGroupHlodAdapter] Cell {cell.Id}: payload {i} is not a LODGroup or GameObject ({payload?.GetType().Name ?? "null"}) — skipping it");

					continue;
				}

				if (groups == null)
					groups = new List<LODGroup>();

				groups.Add(group);
			}

			if (groups != null)
			{
				for (int i = 0; i < groups.Count; i++)
				{
					LODGroup group = groups[i];

					if (preferCrossfade)
					{
						group.animateCrossFading = true;
					}

					group.enabled = true;
				}

				presentedGroups[cell.Id.Ordinal] = groups;
			}

			if (objects != null)
			{
				for (int i = 0; i < objects.Count; i++)
					objects[i].SetActive(true);

				presentedObjects[cell.Id.Ordinal] = objects;
			}
		}

		/// <inheritdoc/>
		public void Hide(IStreamingCell cell)
		{
			if (presentedGroups.TryGetValue(cell.Id.Ordinal, out List<LODGroup> groups))
			{
				for (int i = 0; i < groups.Count; i++)
					if (groups[i] != null)
						groups[i].enabled = false;

				presentedGroups.Remove(cell.Id.Ordinal);
			}

			if (presentedObjects.TryGetValue(cell.Id.Ordinal, out List<GameObject> objects))
			{
				for (int i = 0; i < objects.Count; i++)
					if (objects[i] != null)
						objects[i].SetActive(false);

				presentedObjects.Remove(cell.Id.Ordinal);
			}
		}
	}
}
