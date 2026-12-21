using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Audio.Unity.Editor
{
	/// <summary>
	/// Snapshot editor window — lists registered snapshots with Capture/Restore
	/// controls during Play mode.
	/// </summary>
	public class SnapshotEditorWindow : EditorWindow
	{
		private Vector2 scroll;
		private float blendSeconds = 0.25f;

		[MenuItem("Tools/Heretical Solutions/Audio/Snapshots")]
		public static void Open()
		{
			GetWindow<SnapshotEditorWindow>("Audio Snapshots");
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Audio Snapshots", EditorStyles.boldLabel);

			blendSeconds = EditorGUILayout.Slider("Restore blend (s)", blendSeconds, 0f, 5f);
			EditorGUILayout.Space();

			var bootstrap = AudioBootstrap.Instance;
			if (bootstrap == null || !bootstrap.IsInitialized)
			{
				EditorGUILayout.HelpBox("AudioBootstrap is not initialized. Enter Play mode with an AudioBootstrap in the scene.", MessageType.Info);
				return;
			}

			var board = bootstrap.ControlBoard;

			EditorGUILayout.LabelField("Snapshots", EditorStyles.boldLabel);
			scroll = EditorGUILayout.BeginScrollView(scroll);
			foreach (var name in board.SnapshotNames)
			{
				var snapshot = board.GetSnapshot(name);
				if (snapshot == null) continue;

				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField(snapshot.Name, GUILayout.Width(200));

				if (GUILayout.Button("Capture", GUILayout.Width(70)))
					snapshot.Capture(board);

				if (GUILayout.Button("Restore", GUILayout.Width(70)))
					snapshot.Restore(board, blendSeconds, ControlBoard.SnapshotBlend.Linear);

				EditorGUILayout.EndHorizontal();
			}
			EditorGUILayout.EndScrollView();
		}
	}
}
