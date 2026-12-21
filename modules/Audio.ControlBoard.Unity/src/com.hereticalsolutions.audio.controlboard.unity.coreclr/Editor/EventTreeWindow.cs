using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Audio.Unity.Editor
{
	/// <summary>
	/// Event tree window — lists runtime events on the board with Play/Stop controls
	/// during Play mode.
	/// </summary>
	public class EventTreeWindow : EditorWindow
	{
		private Vector2 scroll;
		private readonly Dictionary<string, List<ControlBoard.IAudioEventInstance>> liveInstances
			= new Dictionary<string, List<ControlBoard.IAudioEventInstance>>();

		[MenuItem("Tools/Heretical Solutions/Audio/Event Tree")]
		public static void Open()
		{
			GetWindow<EventTreeWindow>("Audio Events");
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Audio Events", EditorStyles.boldLabel);
			EditorGUILayout.Space();

			var bootstrap = AudioBootstrap.Instance;
			if (bootstrap == null || !bootstrap.IsInitialized)
			{
				EditorGUILayout.HelpBox("AudioBootstrap is not initialized. Enter Play mode with an AudioBootstrap in the scene.", MessageType.Info);
				return;
			}

			var board = bootstrap.ControlBoard;
			if (board.Events.Count == 0)
			{
				EditorGUILayout.HelpBox("No events registered on the board. Create them via AudioEventAsset.GetRuntime or board.CreateEvent.", MessageType.Info);
				return;
			}

			scroll = EditorGUILayout.BeginScrollView(scroll);
			foreach (var evt in board.Events)
			{
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField(evt.Name, GUILayout.Width(200));
				EditorGUILayout.LabelField($"sources: {evt.Sources.Count}", GUILayout.Width(100));
				EditorGUILayout.LabelField($"bus: {evt.Bus?.Name ?? "Master"}", GUILayout.Width(100));

				if (GUILayout.Button("Play", GUILayout.Width(60)))
				{
					var instance = evt.Play();
					if (!liveInstances.TryGetValue(evt.Name, out var list))
					{
						list = new List<ControlBoard.IAudioEventInstance>();
						liveInstances[evt.Name] = list;
					}
					list.Add(instance);
				}

				if (GUILayout.Button("Stop all", GUILayout.Width(60)))
				{
					if (liveInstances.TryGetValue(evt.Name, out var list))
					{
						foreach (var inst in list)
							inst.Stop();
						list.Clear();
					}
				}

				EditorGUILayout.EndHorizontal();
			}
			EditorGUILayout.EndScrollView();

			if (Application.isPlaying)
				Repaint();
		}
	}
}
