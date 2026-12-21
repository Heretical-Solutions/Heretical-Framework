using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Bake-time direct prefab registry for the
	/// <see cref="DirectPrefabCellLoader"/>: maps the manifest's
	/// <see cref="StreamingAssetEntry.Key"/> strings to prefab
	/// <see cref="GameObject"/> references held directly on this
	/// ScriptableObject — the simplest possible backend (no asset
	/// resolution, no async, no archives). Doubles as the sample driver
	/// backend.
	/// </summary>
	[CreateAssetMenu(
		fileName = "StreamingPrefabRegistry",
		menuName = "HereticalSolutions/WorldStreaming/Streaming Prefab Registry")]
	public sealed class StreamingPrefabRegistry : ScriptableObject
	{
		/// <summary>One key → prefab mapping.</summary>
		[System.Serializable]
		public struct Entry
		{
			/// <summary>
			/// Loader-interpreted key matching the manifest's
			/// <see cref="StreamingAssetEntry.Key"/> for the prefab payload.
			/// </summary>
			public string Key;

			/// <summary>The prefab to present for the key.</summary>
			public GameObject Prefab;
		}

		[SerializeField]
		[Tooltip("Bake-time direct prefab references keyed by the manifest's asset keys.")]
		private Entry[] entries = new Entry[0];

		private Dictionary<string, GameObject> lookup;

		/// <summary>The serialized entries (editor-inspectable view).</summary>
		public IReadOnlyList<Entry> Entries => entries;

		/// <summary>Number of registered entries.</summary>
		public int Count => entries.Length;

		/// <summary>
		/// Replaces the serialized entries (programmatic/bake-time
		/// configuration path — the inspector is the other one). Invalidates
		/// the lookup.
		/// </summary>
		public void SetEntries(Entry[] newEntries)
		{
			entries = newEntries ?? new Entry[0];

			lookup = null;
		}

		/// <summary>
		/// Resolves a manifest asset key to its prefab. Returns false when
		/// the key is not registered or the prefab reference is missing.
		/// </summary>
		public bool TryResolve(string key, out GameObject prefab)
		{
			EnsureLookup();

			if (key != null && lookup.TryGetValue(key, out prefab) && prefab != null)
				return true;

			prefab = null;
			return false;
		}

		private void EnsureLookup()
		{
			if (lookup != null && lookup.Count == entries.Length)
				return;

			lookup = new Dictionary<string, GameObject>(entries.Length);

			for (int i = 0; i < entries.Length; i++)
			{
				if (entries[i].Key == null || entries[i].Prefab == null)
					continue;

				// Last write wins for duplicate keys.
				lookup[entries[i].Key] = entries[i].Prefab;
			}
		}
	}
}
