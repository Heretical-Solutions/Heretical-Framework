using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.MusicPlayer.Audio;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.MusicPlayer.Unity
{
	public class MusicPlayerOverlayGPURenderer
		: AImGuiScreenspaceOverlayGPURenderer
	{
		private IAudioPlayer audioPlayer;

		protected override void Awake()
		{
			base.Awake();

			InitializeAudioPlayer();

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

			if (audioPlayer is System.IDisposable disposable)
			{
				disposable.Dispose();
			}
		}
	}
}
