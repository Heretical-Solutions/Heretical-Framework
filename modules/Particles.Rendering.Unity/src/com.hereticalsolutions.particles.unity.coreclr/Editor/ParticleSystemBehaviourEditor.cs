using UnityEditor;
using UnityEngine;

using HereticalSolutions.Particles;

namespace HereticalSolutions.Particles.Unity.Editor
{
	/// <summary>
	/// Custom inspector for <see cref="ParticleSystemBehaviour"/>. Adds a transport bar
	/// (Play / Pause / Stop / Rewind) and a live-stats block above the default settings
	/// inspector, mirroring Unity's ParticleSystem editor UX.
	/// </summary>
	[CustomEditor(typeof(ParticleSystemBehaviour))]
	[CanEditMultipleObjects]
	public sealed class ParticleSystemBehaviourEditor : UnityEditor.Editor
	{
		private float rewindTime = 0f;
		private ParticleEditModePreview preview;

		private void OnEnable()
		{
			preview = new ParticleEditModePreview((ParticleSystemBehaviour)target);
		}

		private void OnDisable()
		{
			preview?.Dispose();
			preview = null;
		}

		public override void OnInspectorGUI()
		{
			if (Application.isPlaying)
				DrawTransportAndStats();
			else
				DrawEditModePreview();

			EditorGUILayout.Space();

			// Default settings inspector (all the module foldouts/fields).
			DrawDefaultInspector();
		}

		private void DrawEditModePreview()
		{
			var behaviour = (ParticleSystemBehaviour)target;

			EditorGUILayout.BeginVertical(EditorStyles.helpBox);

			EditorGUILayout.LabelField("Edit-Mode Preview (Scene view)", EditorStyles.boldLabel);

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button(preview.IsPlaying ? "Pause" : "Play"))
			{
				if (preview.IsPlaying)
					preview.Pause();
				else
					preview.Play();
			}

			if (GUILayout.Button("Stop"))
				preview.Stop();

			if (GUILayout.Button("Rewind"))
				preview.Rewind(rewindTime);

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("Speed", GUILayout.Width(45));
			float newSpeed = EditorGUILayout.Slider(preview.PreviewSpeed, 0f, 4f);
			if (newSpeed != preview.PreviewSpeed)
				preview.PreviewSpeed = newSpeed;
			EditorGUILayout.EndHorizontal();

			rewindTime = EditorGUILayout.FloatField("Rewind to (s)", rewindTime);

			EditorGUILayout.EndVertical();
		}

		private void DrawTransportAndStats()
		{
			var behaviour = (ParticleSystemBehaviour)target;
			var instance = behaviour.Instance;

			EditorGUILayout.BeginVertical(EditorStyles.helpBox);

			// Transport bar.
			EditorGUILayout.BeginHorizontal();

			bool playing = behaviour.State == ParticlePlaybackState.Playing;
			bool paused = behaviour.State == ParticlePlaybackState.Paused;

			EditorGUI.BeginDisabledGroup(!Application.isPlaying);
			if (GUILayout.Button(playing ? "Pause" : "Play"))
			{
				if (playing)
					behaviour.Pause();
				else
					behaviour.Play();
			}

			if (GUILayout.Button("Stop"))
			{
				behaviour.Stop(true);
			}

			if (GUILayout.Button(paused ? "Resume" : "Rewind"))
			{
				if (paused)
					behaviour.Play();
				else
					behaviour.Rewind(rewindTime);
			}

			EditorGUI.EndDisabledGroup();
			EditorGUILayout.EndHorizontal();

			// Stats.
			var stats = behaviour.Stats;
			if (stats != null)
			{
				EditorGUILayout.LabelField(
					$"State: {behaviour.State}   Time: {instance.Time:F2}s   Alive: {stats.AliveCount}/{stats.PoolCapacity}",
					EditorStyles.miniLabel);
				EditorGUILayout.LabelField(
					$"Spawned/tick: {stats.SpawnedThisTick}   Killed/tick: {stats.KilledThisTick}   Tick: {stats.LastTickMicros} µs",
					EditorStyles.miniLabel);
			}
			else if (!Application.isPlaying)
			{
				EditorGUILayout.LabelField("Enter Play mode to simulate.", EditorStyles.miniLabel);
			}

			EditorGUILayout.EndVertical();
		}
	}
}
