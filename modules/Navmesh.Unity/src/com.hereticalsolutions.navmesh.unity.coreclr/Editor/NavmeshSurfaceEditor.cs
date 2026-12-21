using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

using HereticalSolutions.Navmesh.Unity;

namespace HereticalSolutions.Navmesh.Unity.Editor
{
	/// <summary>
	/// Inspector for <see cref="NavmeshSurface"/>: bake/clear buttons, bake stats,
	/// stale-bake warning, asset persistence. One editor serves all geometry
	/// source modes (it replaces the ~95%-duplicated legacy editor pair).
	/// </summary>
	[CustomEditor(typeof(NavmeshSurface))]
	public class NavmeshSurfaceEditor : UnityEditor.Editor
	{
		[SerializeField]
		private NavmeshPathTestTool _pathTestTool = new NavmeshPathTestTool();

		public override void OnInspectorGUI()
		{
			var surface = (NavmeshSurface)target;

			DrawDefaultInspector();

			EditorGUILayout.Space(8);

			// Stale-bake badge: settings changed since the asset was baked.
			if (surface.Asset != null && surface.Asset.HasData && surface.IsBakeStale())
			{
				EditorGUILayout.HelpBox(
					"Bake settings changed since this navmesh was baked. Re-bake to apply them.",
					MessageType.Warning);
			}

			if (surface.Asset != null && surface.Asset.HasData)
			{
				var info = surface.Asset.BakeInfo;
				EditorGUILayout.HelpBox(
					$"Baked: cell {info.CellSize}/{info.CellHeight} · agent h{info.AgentHeight} r{info.AgentRadius} climb {info.AgentMaxClimb} slope {info.AgentMaxSlope}° · DotRecast {info.DotRecastVersion}\n" +
					$"Asset: {(surface.Asset.DisplayMesh != null ? surface.Asset.DisplayMesh.vertexCount : 0)} verts · tile data {surface.Asset.DetourTileData.Length} bytes",
					MessageType.Info);
			}
			else
			{
				EditorGUILayout.HelpBox("No baked navmesh. Use Bake Navmesh below.", MessageType.None);
			}

			EditorGUILayout.Space(4);

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Bake Navmesh", GUILayout.Height(30)))
			{
				Bake(surface);
			}

			using (new EditorGUI.DisabledScope(surface.Asset == null))
			{
				if (GUILayout.Button("Clear Navmesh", GUILayout.Height(30)))
				{
					surface.ClearBaked();
					EditorUtility.SetDirty(surface);
				}
			}

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(8);

			// Scene-view path testing (single shared tool for all source modes).
			_pathTestTool.DrawInspector(surface);
		}

		private void OnSceneGUI()
		{
			_pathTestTool.OnSceneGUI((NavmeshSurface)target);
		}

		private bool RequiresConstantRepaint()
		{
			return _pathTestTool.Enabled;
		}

		private void Bake(NavmeshSurface surface)
		{
			var asset = surface.Bake();

			if (asset == null)
			{
				Debug.LogWarning($"'{surface.name}': bake failed — see warnings above.");
				return;
			}

			PersistAsset(surface, asset);

			EditorUtility.SetDirty(surface);
			EditorSceneManager.MarkSceneDirty(surface.gameObject.scene);
		}

		/// <summary>
		/// Persists the baked asset next to the scene ("Navmeshes/" folder, keyed
		/// by the surface's GlobalObjectId) and assigns it to the surface.
		/// </summary>
		private static void PersistAsset(NavmeshSurface surface, NavmeshAsset asset)
		{
			var scene = surface.gameObject.scene;

			if (string.IsNullOrEmpty(scene.path))
			{
				Debug.LogWarning($"'{surface.name}': save the scene before baking so the navmesh asset can be persisted next to it.");
				return;
			}

			string sceneDirectory = System.IO.Path.GetDirectoryName(scene.path);
			string folder = sceneDirectory + "/Navmeshes";

			if (!AssetDatabase.IsValidFolder(folder))
				AssetDatabase.CreateFolder(sceneDirectory, "Navmeshes");

			string id = GlobalObjectId.GetGlobalObjectIdSlow(surface).ToString();
			string safeId = id.Replace(':', '_').Replace('/', '_').Replace('\\', '_');
			string assetPath = $"{folder}/Navmesh_{safeId}.asset";

			var existing = AssetDatabase.LoadAssetAtPath<NavmeshAsset>(assetPath);

			if (existing != null && existing != asset)
			{
				// Replace contents of the existing asset (keeps references stable).
				existing.Populate(
					asset.DisplayMesh,
					asset.DetourTileData,
					asset.GetBounds(),
					asset.BakeInfo,
					asset.MaxVertsPerPoly,
					asset.SourceScenePath);
				asset = existing;
			}
			else if (existing == null)
			{
				AssetDatabase.CreateAsset(asset, assetPath);
			}

			// Store the display mesh as a sub-asset (avoid double-storage in the SO).
			if (asset.DisplayMesh != null && !AssetDatabase.IsSubAsset(asset.DisplayMesh))
			{
				AssetDatabase.AddObjectToAsset(asset.DisplayMesh, asset);
			}

			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();

			// Assign the persisted asset back to the surface.
			var so = new SerializedObject(surface);
			var assetProperty = so.FindProperty("_asset");
			if (assetProperty != null)
			{
				assetProperty.objectReferenceValue = asset;
				so.ApplyModifiedPropertiesWithoutUndo();
			}

			Debug.Log($"'{surface.name}': navmesh baked to {assetPath} ({asset.DetourTileData.Length} bytes tile data).");
		}
	}
}
