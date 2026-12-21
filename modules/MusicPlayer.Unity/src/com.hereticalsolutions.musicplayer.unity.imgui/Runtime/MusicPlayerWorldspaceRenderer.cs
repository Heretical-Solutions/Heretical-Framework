using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.MusicPlayer.Audio;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.MusicPlayer.Unity
{
	/// <summary>
	/// Worldspace renderer for the Winamp-style music player.
	/// Attach this to a GameObject to display the music player in 3D world space.
	/// </summary>
	public class MusicPlayerWorldspaceRenderer
		: AImGuiWorldspaceRenderer
	{
		private IAudioPlayer audioPlayer;

		protected override void Awake()
		{
			base.Awake();

			// Initialize audio player
			InitializeAudioPlayer();

			// Create content with audio player
			drawable = new WinampStyleMusicPlayerContent(
				audioPlayer,
				imguiController.IO,
				logger);
		}

		private void InitializeAudioPlayer()
		{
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

		protected override void OnDestroy()
		{
			base.OnDestroy();

			// Clean up audio player
			if (audioPlayer is System.IDisposable disposable)
			{
				disposable.Dispose();
			}
		}
	}
}
