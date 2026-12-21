using System;
using System.Collections.Generic;

using UnityEngine;

using UnityScene = UnityEngine.SceneManagement.Scene;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

using HereticalSolutions.SpacePartitioning;

using HereticalSolutions.WorldStreaming.Unity;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// One renderer's slice payload: its stable content key, TRUE world
	/// bounds (renderer bounds — rotation already accounted for, spec §2.1)
	/// and its authoring override.
	/// </summary>
	public readonly struct RendererSliceInfo
	{
		/// <summary>The renderer.</summary>
		public readonly Renderer Renderer;

		/// <summary>Stable content key (prefab asset guid, scene-object key otherwise).</summary>
		public readonly string ContentKey;

		/// <summary>True world-space AABB.</summary>
		public readonly AABB3 WorldBounds;

		/// <summary>Authoring override on the renderer's GameObject, or null.</summary>
		public readonly StreamingCellAuthoring Authoring;

		public RendererSliceInfo(
			Renderer renderer,
			string contentKey,
			in AABB3 worldBounds,
			StreamingCellAuthoring authoring)
		{
			Renderer = renderer;
			ContentKey = contentKey;
			WorldBounds = worldBounds;
			Authoring = authoring;
		}
	}

	/// <summary>
	/// Unity-side slicer (spec §6 WorldSlicer): collects the scene's
	/// renderers, resolves stable content keys, runs the engine-free
	/// <see cref="WorldSliceCore"/> and writes the assignments back onto
	/// <see cref="StreamingCellAuthoring"/> components. NEVER moves objects.
	/// </summary>
	public static class WorldSlicer
	{
		/// <summary>
		/// Collects the renderers of a scene: enabled renderers (plus
		/// disabled ones when <paramref name="includeInactive"/>) whose
		/// authoring override does not explicitly exclude them. Renderers
		/// hidden from edits (hide flags) are skipped.
		/// </summary>
		public static List<RendererSliceInfo> CollectRenderers(
			UnityScene scene,
			bool includeInactive = false)
		{
			var result = new List<RendererSliceInfo>();

			if (!scene.IsValid())
				return result;

			GameObject[] roots = scene.GetRootGameObjects();

			var rendererScratch = new List<Renderer>(64);

			for (int r = 0; r < roots.Length; r++)
			{
				rendererScratch.Clear();

				roots[r].GetComponentsInChildren(includeInactive, rendererScratch);

				for (int i = 0; i < rendererScratch.Count; i++)
				{
					Renderer renderer = rendererScratch[i];

					if (renderer == null)
						continue;

					if (((int)renderer.hideFlags & (int)HideFlags.HideInHierarchy) != 0)
						continue;

					GameObject go = renderer.gameObject;

					StreamingCellAuthoring authoring =
						go.GetComponent<StreamingCellAuthoring>();

					string key = ResolveContentKey(go);

					AABB3 bounds = WorldStreamingUnityConversions.ToAABB3(
						renderer.bounds);

					result.Add(
						new RendererSliceInfo(renderer, key, in bounds, authoring));
				}
			}

			return result;
		}

		/// <summary>
		/// Slices the collected renderers (override-aware, spec §2.1).
		/// Pure — writes nothing.
		/// </summary>
		public static WorldSliceResult Slice(
			in WorldSliceSettings settings,
			IReadOnlyList<RendererSliceInfo> renderers)
		{
			var items = new WorldSliceItem[renderers.Count];

			for (int i = 0; i < renderers.Count; i++)
			{
				RendererSliceInfo info = renderers[i];

				items[i] = new WorldSliceItem(
					info.ContentKey,
					in info.WorldBounds,
					info.Authoring != null && info.Authoring.HasOverride,
					info.Authoring != null ? info.Authoring.OverrideCellKeys : null,
					info.Authoring != null
						? info.Authoring.CellFlags
						: StreamingCellFlags.None);
			}

			return WorldSliceCore.Slice(in settings, items);
		}

		/// <summary>
		/// Writes the slice assignments back: adds missing
		/// <see cref="StreamingCellAuthoring"/> components (unless
		/// <paramref name="addMissingComponents"/> is false) and records the
		/// assigned cell keys. Undo-supported; marks components dirty.
		/// </summary>
		public static int WriteAssignments(
			WorldSliceResult result,
			IReadOnlyList<RendererSliceInfo> renderers,
			bool addMissingComponents = true)
		{
			if (result == null || renderers == null)
				return 0;

			int written = 0;

			for (int c = 0; c < result.Cells.Count; c++)
			{
				WorldSliceCell cell = result.Cells[c];

				for (int i = 0; i < cell.ItemIndices.Count; i++)
				{
					RendererSliceInfo info = renderers[cell.ItemIndices[i]];

					StreamingCellAuthoring authoring = info.Authoring;

					if (authoring == null)
					{
						if (!addMissingComponents)
							continue;

						authoring = UnityEditor.Undo.AddComponent<StreamingCellAuthoring>(
							info.Renderer.gameObject);
					}

					UnityEditor.Undo.RecordObject(
						authoring,
						"World Streaming Slice Assignment");

					// Merge the cell key into the renderer's assignment set.
					string[] current = authoring.AssignmentKeys;

					bool present = false;

					for (int k = 0; k < current.Length; k++)
						if (string.Equals(current[k], cell.Key, StringComparison.Ordinal))
						{
							present = true;
							break;
						}

					if (!present)
					{
						var keys = new string[current.Length + 1];

						Array.Copy(current, keys, current.Length);

						keys[current.Length] = cell.Key;

						Array.Sort(keys, StringComparer.Ordinal);

						authoring.SetAssignmentKeys(keys);
					}

					UnityEditor.EditorUtility.SetDirty(authoring);

					written++;
				}
			}

			return written;
		}

		/// <summary>
		/// Clears every write-back assignment on the renderers (the manual
		/// overrides are left untouched).
		/// </summary>
		public static int ClearAssignments(IReadOnlyList<RendererSliceInfo> renderers)
		{
			if (renderers == null)
				return 0;

			int cleared = 0;

			for (int i = 0; i < renderers.Count; i++)
			{
				StreamingCellAuthoring authoring = renderers[i].Authoring;

				if (authoring == null || authoring.AssignmentKeys.Length == 0)
					continue;

				UnityEditor.Undo.RecordObject(
					authoring,
					"Clear World Streaming Slice Assignments");

				authoring.ClearAssignmentKeys();

				UnityEditor.EditorUtility.SetDirty(authoring);

				cleared++;
			}

			return cleared;
		}

		/// <summary>
		/// Resolves the stable content key of a GameObject: the prefab
		/// asset's GUID for prefab instances, a deterministic scene-object
		/// key otherwise.
		/// </summary>
		public static string ResolveContentKey(GameObject go)
		{
			if (go == null)
				return string.Empty;

			GameObject root =
				UnityEditor.PrefabUtility.GetOutermostPrefabInstanceRoot(go);

			if (root != null)
			{
				string path =
					UnityEditor.AssetDatabase.GetAssetPath(root);

				if (!string.IsNullOrEmpty(path)
					&& UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
						root, out string guid, out long _))
				{
					return guid;
				}
			}

			return $"scene:{go.name}";
		}
	}
}
