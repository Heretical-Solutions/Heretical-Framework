using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Audio.Unity.Editor
{
	/// <summary>
	/// RTPC editor window — live RTPC values with sliders during play mode.
	/// </summary>
	public class RtpcEditorWindow : EditorWindow
	{
		private Vector2 scroll;

		[MenuItem("Tools/Heretical Solutions/Audio/RTPC Editor")]
		public static void Open()
		{
			GetWindow<RtpcEditorWindow>("RTPC Editor");
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("RTPCs", EditorStyles.boldLabel);
			EditorGUILayout.Space();

			var bootstrap = AudioBootstrap.Instance;
			if (bootstrap == null || !bootstrap.IsInitialized)
			{
				EditorGUILayout.HelpBox("AudioBootstrap is not initialized. Enter Play mode with an AudioBootstrap in the scene.", MessageType.Info);
				return;
			}

			var board = bootstrap.ControlBoard;
			if (board.Rtpcs.Count == 0)
			{
				EditorGUILayout.HelpBox("No RTPCs registered on the board.", MessageType.Info);
				return;
			}

			scroll = EditorGUILayout.BeginScrollView(scroll);
			foreach (var rtpc in board.Rtpcs)
			{
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField(rtpc.Name, GUILayout.Width(160));
				float newValue = EditorGUILayout.Slider(rtpc.Value, rtpc.Min, rtpc.Max);
				if (!Mathf.Approximately(newValue, rtpc.Value))
					rtpc.Value = newValue;
				EditorGUILayout.LabelField($"→ {rtpc.EvaluatedValue:F2}", GUILayout.Width(80));
				EditorGUILayout.EndHorizontal();
			}
			EditorGUILayout.EndScrollView();

			if (Application.isPlaying)
				Repaint();
		}
	}
}
