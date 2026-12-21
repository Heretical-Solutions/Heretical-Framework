#if UNITY_EDITOR
using HereticalSolutions.ScreenRecording.Encoder.FFmpeg;
using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.ScreenRecording.Editor
{
	/// <summary>
	/// Inspector for <see cref="ScreenRecorderBehaviour"/> that surfaces the FFmpeg
	/// native environment status (installed / ABI-valid / which encoders) and offers
	/// a one-click install/repair, so a missing or wrong-version FFmpeg is obvious in
	/// the Editor instead of failing at record time.
	/// </summary>
	[CustomEditor(typeof(ScreenRecorderBehaviour))]
	public sealed class ScreenRecorderBehaviourEditor
		: UnityEditor.Editor
	{
		public override void OnInspectorGUI()
		{
			DrawDefaultInspector();

			EditorGUILayout.Space();
			EditorGUILayout.LabelField("FFmpeg Backend", EditorStyles.boldLabel);

			DrawFFmpegStatus();

			EditorGUILayout.Space();

			if (GUILayout.Button("Validate FFmpeg Environment"))
			{
				FFmpegBootstrapperMenu.ValidateEnvironment();
			}

			if (GUILayout.Button("Install / Repair FFmpeg (this platform)"))
			{
				FFmpegBootstrapperMenu.InstallCurrentPlatform();
			}
		}

		private static void DrawFFmpegStatus()
		{
			if (!FFmpegEnvironment.IsAvailable)
			{
				EditorGUILayout.HelpBox(
					"FFmpeg native binaries are NOT available. Recording will not work. " +
					"Click \"Install / Repair FFmpeg\" to download the pinned LGPL build.",
					MessageType.Error);
				return;
			}

			try
			{
				var report = FFmpegEnvironment.Validate();

				EditorGUILayout.HelpBox(
					$"FFmpeg OK — {report.Versions}. Encoders: {string.Join(", ", report.AvailableEncoders)}.",
					MessageType.Info);
			}
			catch (FFmpegEnvironmentException ex)
			{
				EditorGUILayout.HelpBox(
					"FFmpeg is present but failed validation:\n" + ex.Message,
					MessageType.Warning);
			}
		}
	}
}
#endif
