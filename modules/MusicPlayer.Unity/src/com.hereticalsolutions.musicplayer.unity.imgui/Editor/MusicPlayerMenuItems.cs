using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.MusicPlayer.Unity.Editor
{
	/// <summary>
	/// Unity editor menu items for creating music player renderers in the scene.
	/// </summary>
	public static class MusicPlayerMenuItems
	{
		[MenuItem("Tools/Heretical Solutions/Music Player/Create Worldspace Player (SDL)", false, 10)]
		private static void CreateWorldspacePlayer()
		{
			var go = new GameObject("Music Player (Worldspace)");

			go.AddComponent<MusicPlayerWorldspaceRenderer>();

			Selection.activeGameObject = go;

			Undo.RegisterCreatedObjectUndo(
				go,
				"Create Worldspace Music Player");
		}

		[MenuItem("Tools/Heretical Solutions/Music Player/Create Worldspace Player (GPU)", false, 10)]
		private static void CreateWorldspaceGPUPlayer()
		{
			var go = new GameObject("Music Player (Worldspace GPU)");

			go.AddComponent<MusicPlayerWorldspaceGPURenderer>();

			Selection.activeGameObject = go;

			Undo.RegisterCreatedObjectUndo(
				go,
				"Create Worldspace GPU Music Player");
		}

		[MenuItem("Tools/Heretical Solutions/Music Player/Create Overlay Player (SDL)", false, 10)]
		private static void CreateOverlayPlayer()
		{
			var go = new GameObject("Music Player (Overlay)");

			go.AddComponent<MusicPlayerOverlayRenderer>();

			Selection.activeGameObject = go;

			Undo.RegisterCreatedObjectUndo(
				go,
				"Create Overlay Music Player");
		}

		[MenuItem("Tools/Heretical Solutions/Music Player/Create Overlay Player (GPU)", false, 10)]
		private static void CreateOverlayGPUPlayer()
		{
			var go = new GameObject("Music Player (Overlay GPU)");

			go.AddComponent<MusicPlayerOverlayGPURenderer>();

			Selection.activeGameObject = go;

			Undo.RegisterCreatedObjectUndo(
				go,
				"Create Overlay GPU Music Player");
		}
	}
}
