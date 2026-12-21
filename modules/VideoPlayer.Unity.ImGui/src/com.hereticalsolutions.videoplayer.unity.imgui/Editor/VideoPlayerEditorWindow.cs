using UnityEditor;

using HereticalSolutions.DearImGui.Unity;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using HereticalSolutions.VideoPlayer.ImGui;
using HereticalSolutions.VideoPlayer.Playlist;
using HereticalSolutions.VideoPlayer.Unity;
using HereticalSolutions.VideoPlayer.Unity.Factories;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.VideoPlayer.Unity.ImGui.Editor
{
	/// <summary>
	/// Editor-window video player host ("playable in editor"): hosts the shared
	/// <see cref="VideoPlayerContent"/> over the SDL software renderer. Frames
	/// reach the window through <see cref="SdlVideoTextureSource"/> — the second
	/// <see cref="IVideoTextureSource"/> binding, proving the seam serves a
	/// non-GPU texture path inside Unity itself.
	/// </summary>
	public class VideoPlayerEditorWindow
		: AImGuiSDLEditorWindow
	{
		private IVideoPlayer player;

		private UnityVideoPlayerAdapter adapter;

		private VideoPlaylist playlist;

		private VideoPlayerContent content;

		private SdlVideoTextureSource textureSource;

		private ILogger logger;

		[MenuItem("Tools/Heretical Solutions/Video Player/Video Player Window")]
		public static void ShowWindow()
		{
			var wnd = GetWindow<VideoPlayerEditorWindow>();

			wnd.titleContent = new UnityEngine.GUIContent("Video Player");

			wnd.Show();
		}

		protected override unsafe void OnEnable()
		{
			base.OnEnable();

			logger = LoggerFactoryUnity.BuildDefaultUnityLogger(GetType());

			player = UnityVideoPlayerFactory.Create(logger: logger);

			adapter = new UnityVideoPlayerAdapter(player);

			playlist = new VideoPlaylist();

			textureSource = new SdlVideoTextureSource(
				adapter,
				renderer.SDL,
				renderingContext,
				message => logger?.Prepare(GetType(), ESeverity.WARNING).LogWarning(message));

			var options = new VideoPlayerContentOptions
			{
				OpenFileCallback = () => EditorUtility.OpenFilePanelWithFilters(
					"Select Video File",
					"",
					new[] { "Video Files", "mp4,avi,mkv,mov,wmv,flv,webm,m4v", "All Files", "*" }),
			};

			content = new VideoPlayerContent(
				player,
				playlist,
				textureSource,
				options);

			drawable = new ImGuiVideoPlayerDrawable(content);
		}

		protected override void BuildUI()
		{
			// Pump the player and upload the newest frame before drawing.
			// Defensive: a pump/upload exception must surface, not silently leave
			// the video area showing a placeholder.
			try
			{
				adapter?.Pump();

				textureSource?.Upload();
			}
			catch (System.Exception ex)
			{
				logger?.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"Video pump/upload failed: {ex}");
			}

			base.BuildUI();
		}

		protected override void OnDisable()
		{
			content?.Dispose();

			textureSource?.Dispose();

			adapter?.Dispose();

			if (player != null)
				_ = DisposePlayerAsync();

			base.OnDisable();
		}

		private async System.Threading.Tasks.Task DisposePlayerAsync()
		{
			try
			{
				await player.DisposeAsync();
			}
			catch (System.Exception ex)
			{
				logger?.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"Error disposing video player: {ex.Message}");
			}
		}
	}
}
