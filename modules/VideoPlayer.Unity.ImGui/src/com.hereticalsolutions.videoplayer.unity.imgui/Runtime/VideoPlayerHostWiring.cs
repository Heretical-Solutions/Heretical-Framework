using System;

using UnityEngine;

using HereticalSolutions.Logging;

using HereticalSolutions.VideoPlayer.ImGui;
using HereticalSolutions.VideoPlayer.Playlist;
using HereticalSolutions.VideoPlayer.Unity.Factories;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.VideoPlayer.Unity.ImGui
{
	/// <summary>
	/// Shared wiring for the video player hosts: creates the player, adapter,
	/// playlist, texture source, and content through the Unity factory, applies
	/// the inspector configuration, and pumps the adapter. Factored as a helper
	/// (not a base class) because the hosts must inherit the DearImGui renderer
	/// bases, which own Awake/Update/OnDestroy.
	/// </summary>
	public sealed class VideoPlayerHostWiring
		: IDisposable
	{
		private IVideoPlayer player;

		private UnityVideoPlayerAdapter adapter;

		private VideoPlaylist playlist;

		private VideoPlayerContent content;

		private bool initialized;

		/// <summary>Optional pre-built player (DI). Set before <see cref="Initialize"/>.</summary>
		public IVideoPlayer InjectedPlayer { get; set; }

		public IVideoPlayer Player => player;

		public UnityVideoPlayerAdapter Adapter => adapter;

		public VideoPlaylist Playlist => playlist;

		public VideoPlayerContent Content => content;

		public bool IsInitialized => initialized;

		/// <summary>
		/// Builds the graph. <paramref name="createTextureSource"/> is the host's
		/// renderer-specific texture binding (receives the adapter).
		/// </summary>
		public void Initialize(
			ILogger logger,
			Func<UnityVideoPlayerAdapter, IVideoTextureSource> createTextureSource,
			VideoPlayerContentOptions options)
		{
			if (initialized)
				return;

			player = InjectedPlayer ?? UnityVideoPlayerFactory.Create(logger: logger);

			adapter = new UnityVideoPlayerAdapter(player);

			playlist = new VideoPlaylist();

			content = new VideoPlayerContent(
				player,
				playlist,
				createTextureSource(adapter),
				options);

			initialized = true;
		}

		public void ApplyConfiguration(
			float volume,
			bool loop,
			float playbackRate)
		{
			if (player == null)
				return;

			player.Volume = volume;
			player.IsLooping = loop;
			player.PlaybackRate = playbackRate;
		}

		/// <summary>Pumps the adapter once per frame from the host's update loop.</summary>
		public void Pump()
		{
			adapter?.Pump();
		}

		/// <summary>Loads a source and optionally plays it when ready.</summary>
		public void LoadSource(
			string pathOrUrl,
			bool playWhenReady,
			ILogger logger,
			Type logContext)
		{
			if (string.IsNullOrEmpty(pathOrUrl) || player == null)
				return;

			async void Load()
			{
				try
				{
					await player.LoadAsync(VideoSource.FromUri(pathOrUrl));

					if (playWhenReady)
						player.Play();
				}
				catch (Exception ex)
				{
					logger?.Prepare(logContext, ESeverity.ERROR)
						.LogError($"Failed to load '{pathOrUrl}': {ex.Message}");
				}
			}

			Load();
		}

		public void Dispose()
		{
			content?.Dispose();

			adapter?.Dispose();

			if (player != null)
			{
				_ = DisposePlayerAsync();
			}
		}

		private async System.Threading.Tasks.Task DisposePlayerAsync()
		{
			try
			{
				await player.DisposeAsync();
			}
			catch
			{
				// Disposal must not throw.
			}
		}

		/// <summary>Builds default content options for Unity hosts.</summary>
		public static VideoPlayerContentOptions DefaultOptions(
			EVideoFitMode fitMode)
		{
			return new VideoPlayerContentOptions
			{
				InitialFitMode = fitMode,
#if UNITY_EDITOR
				OpenFileCallback = () => UnityEditor.EditorUtility.OpenFilePanelWithFilters(
					"Select Video File",
					"",
					new[] { "Video Files", "mp4,avi,mkv,mov,wmv,flv,webm,m4v", "All Files", "*" }),
#endif
			};
		}
	}
}
