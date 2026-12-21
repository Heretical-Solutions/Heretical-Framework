using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Audio.Unity.Editor
{
	/// <summary>
	/// ControlBoard window — shows the live bus hierarchy with volumes, mute/solo,
	/// and effective volume readout while the bootstrap is running.
	/// </summary>
	public class ControlBoardWindow : EditorWindow
	{
		private Vector2 scroll;

		[MenuItem("Tools/Heretical Solutions/Audio/Control Board")]
		public static void Open()
		{
			GetWindow<ControlBoardWindow>("Audio Control Board");
		}

		private void OnEnable()
		{
			EditorApplication.playModeStateChanged += OnPlayModeChanged;
		}

		private void OnDisable()
		{
			EditorApplication.playModeStateChanged -= OnPlayModeChanged;
		}

		private void OnPlayModeChanged(PlayModeStateChange _) => Repaint();

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Audio Control Board", EditorStyles.boldLabel);
			EditorGUILayout.Space();

			var bootstrap = AudioBootstrap.Instance;
			if (bootstrap == null || !bootstrap.IsInitialized)
			{
				EditorGUILayout.HelpBox("AudioBootstrap is not initialized. Enter Play mode with an AudioBootstrap in the scene.", MessageType.Info);
				return;
			}

			var board = bootstrap.ControlBoard;
			if (board == null)
			{
				EditorGUILayout.HelpBox("ControlBoard not available.", MessageType.Warning);
				return;
			}

			var driver = board.Engine.ActiveDriver;
			EditorGUILayout.LabelField("Active driver", driver?.Info.Name ?? "(none)");
			EditorGUILayout.LabelField("Voices", $"{driver?.ActiveVoiceCount ?? 0} / {driver?.MaxVoiceCount ?? 0}");

			EditorGUILayout.Space();
			EditorGUILayout.LabelField("Buses", EditorStyles.boldLabel);

			scroll = EditorGUILayout.BeginScrollView(scroll);
			DrawBus(board.MasterBus, 0, board);
			foreach (var bus in board.Buses)
			{
				if (bus.Parent == board.MasterBus)
					DrawBus(bus, 1, board);
			}
			EditorGUILayout.EndScrollView();

			// Repaint periodically during play for live readouts.
			if (Application.isPlaying)
				Repaint();
		}

		private void DrawBus(HereticalSolutions.Audio.ControlBoard.IBus bus, int depth, HereticalSolutions.Audio.ControlBoard.IControlBoard board)
		{
			EditorGUILayout.BeginHorizontal();
			GUILayout.Space(depth * 14f);

			EditorGUILayout.LabelField(bus.Name, GUILayout.Width(140));

			float newVolume = EditorGUILayout.Slider(bus.Volume, 0f, 1f);
			if (!Mathf.Approximately(newVolume, bus.Volume))
				bus.Volume = newVolume;

			bool newMuted = EditorGUILayout.ToggleLeft("M", bus.IsMuted, GUILayout.Width(30));
			if (newMuted != bus.IsMuted)
				bus.IsMuted = newMuted;

			bool newSoloed = EditorGUILayout.ToggleLeft("S", bus.IsSoloed, GUILayout.Width(30));
			if (newSoloed != bus.IsSoloed)
				bus.IsSoloed = newSoloed;

			EditorGUILayout.LabelField($"eff: {bus.EffectiveVolume:F2}", GUILayout.Width(80));
			EditorGUILayout.EndHorizontal();

			// Children of this bus
			foreach (var child in board.Buses)
			{
				if (ReferenceEquals(child.Parent, bus))
					DrawBus(child, depth + 1, board);
			}
		}
	}
}
