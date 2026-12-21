using System;
using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.MusicPlayer.Audio;
using UnityEditor;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.MusicPlayer.Unity.Editor
{
	/// <summary>
	/// Editor window for the Winamp-style music player.
	/// Open via Tools > Heretical Solutions > Music Player > Music Player Window.
	/// </summary>
	public class MusicPlayerEditorWindow
		: AImGuiSDLEditorWindow
	{
		private static IAudioPlayer audioPlayer;

		private static ILogger logger;

		[MenuItem("Tools/Heretical Solutions/Music Player/Music Player Window")]
		public static void ShowWindow()
		{
			var wnd = GetWindow<MusicPlayerEditorWindow>();

			wnd.titleContent = new UnityEngine.GUIContent("🎵 Music Player");

			wnd.Show();
		}

		protected override void OnEnable()
		{
			base.OnEnable();

			// Initialize audio player if needed
			if (audioPlayer == null)
			{
				LoggerFactory loggerFactory = new LoggerFactory();

				LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

				logger = loggerBuilder.BuildDefaultUnityLogger(GetType());

				audioPlayer = new AudioPlayerOpenALSoft(logger);

				if (!audioPlayer.Initialize())
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError("Failed to initialize audio player");
				}
			}

			// Create content with audio player
			drawable = new WinampStyleMusicPlayerContent(
				audioPlayer,
				imguiController.IO,
				logger);

			// Register for editor update
			EditorApplication.update += OnEditorUpdate;
		}

		private void OnDisable()
		{
			// Unregister from editor update
			EditorApplication.update -= OnEditorUpdate;

			// Note: Don't dispose audio player here as it's static and shared
		}

		private void OnEditorUpdate()
		{
			// Force repaint while playing to keep FFT visualization updating
			if (audioPlayer != null
				&& audioPlayer.IsPlaying)
			{
				Repaint();
			}
		}
	}
}
