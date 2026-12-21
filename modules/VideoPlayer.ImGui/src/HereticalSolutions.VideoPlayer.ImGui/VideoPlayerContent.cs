using System;
using System.IO;

using HereticalSolutions.VideoPlayer;

using ImGuiNET;

// The file's own namespace (…VideoPlayer.ImGui) shadows the ImGuiNET.ImGui class,
// so the static API is aliased under a distinct, non-colliding name.
using ImGuiApi = global::ImGuiNET.ImGui;

namespace HereticalSolutions.VideoPlayer.ImGui
{
	/// <summary>
	/// Engine-agnostic ImGui video player content: title bar, video area,
	/// transport, rate, progress, volume, loop, fit selector, track selectors,
	/// playlist, load button, status line. Pure C# + ImGui.NET — no UnityEngine,
	/// no DearImGui.Unity.
	///
	/// Events-driven, never polls: display state is cached from
	/// <see cref="IVideoPlayer"/> events; <see cref="Draw"/> is pure rendering +
	/// input. Playback logic lives in the player, playlist logic in the playlist,
	/// texture bookkeeping in the host's <see cref="IVideoTextureSource"/>.
	/// </summary>
	public sealed class VideoPlayerContent
	{
		private readonly IVideoPlayer player;

		private readonly IVideoPlaylist playlist;

		private readonly IVideoTextureSource textureSource;

		private readonly VideoPlayerContentOptions options;

		// Cached display state (from events; never polled).
		private EVideoPlayerState cachedState = EVideoPlayerState.Uninitialized;

		private string statusMessage = "Ready";

		private string errorMessage;

		// Transport display state.
		private float volume = 1f;

		private float playbackRate = 1f;

		public VideoPlayerContent(
			IVideoPlayer player,
			IVideoPlaylist playlist,
			IVideoTextureSource textureSource,
			VideoPlayerContentOptions options = null)
		{
			this.player = player ?? throw new ArgumentNullException(nameof(player));
			this.playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
			this.textureSource = textureSource ?? throw new ArgumentNullException(nameof(textureSource));
			this.options = options ?? new VideoPlayerContentOptions();

			FitMode = this.options.InitialFitMode;

			volume = player.Volume;
			playbackRate = player.PlaybackRate;
			cachedState = player.State;

			player.StateChanged += OnStateChanged;
			player.ErrorOccurred += OnErrorOccurred;
			player.Loaded += OnLoaded;
			player.EndReached += OnEndReached;
		}

		/// <summary>Window title for hosts that wrap the content in a window.</summary>
		public string WindowTitle => ">>> Video Player <<<";

		/// <summary>Runtime-settable video fit mode; initial value comes from options.</summary>
		public EVideoFitMode FitMode { get; set; }

		/// <summary>Detach from the player's events (hosts call on teardown).</summary>
		public void Dispose()
		{
			player.StateChanged -= OnStateChanged;
			player.ErrorOccurred -= OnErrorOccurred;
			player.Loaded -= OnLoaded;
			player.EndReached -= OnEndReached;
		}

		/// <summary>
		/// Renders the content. <paramref name="renderModeWindow"/> controls window
		/// chrome: true = wrap in an ImGui window; false = embedded (fullscreen host).
		/// </summary>
		public void Draw(bool renderModeWindow)
		{
			if (renderModeWindow)
			{
				ImGuiApi.SetNextWindowSize(
					new System.Numerics.Vector2(800, 700),
					ImGuiCond.FirstUseEver);

				ImGuiApi.Begin(WindowTitle, ImGuiWindowFlags.NoCollapse);
			}

			DrawTitleBar();

			ImGuiApi.Separator();

			DrawVideoArea();

			ImGuiApi.Separator();

			DrawTransport();

			ImGuiApi.Separator();

			DrawProgressBar();

			ImGuiApi.Separator();

			DrawViewRow();

			ImGuiApi.Separator();

			if (options.ShowTrackSelectors)
			{
				DrawTrackSelectors();

				ImGuiApi.Separator();
			}

			if (options.ShowPlaylist && playlist != null)
			{
				DrawPlaylist();

				ImGuiApi.Separator();
			}

			DrawLoadButton();

			ImGuiApi.Separator();

			DrawStatusLine();

			if (renderModeWindow)
				ImGuiApi.End();
		}

		#region Sections

		private void DrawTitleBar()
		{
			ImGuiApi.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.2f, 0.6f, 1.0f, 1.0f));

			string displayName = !string.IsNullOrEmpty(player.CurrentSource)
				? Path.GetFileName(player.CurrentSource)
				: "No video loaded";

			ImGuiApi.Text($">> {displayName}");

			ImGuiApi.PopStyleColor();
		}

		private void DrawVideoArea()
		{
			var region = ImGuiApi.GetContentRegionAvail();

			float regionW = region.X;

			float regionH = Math.Min(regionW / (textureSource?.Width > 0 ? (float)textureSource.Width / textureSource.Height : VideoFitUtility.DefaultAspect), 400f);

			float videoAspect = textureSource != null && textureSource.Height > 0
				? (float)textureSource.Width / textureSource.Height
				: VideoFitUtility.DefaultAspect;

			VideoFitUtility.Compute(
				regionW,
				regionH,
				videoAspect,
				FitMode,
				out float drawX,
				out float drawY,
				out float drawW,
				out float drawH,
				out float uvX,
				out float uvY,
				out float uvW,
				out float uvH);

			var drawList = ImGuiApi.GetWindowDrawList();

			var cursor = ImGuiApi.GetCursorScreenPos();

			// Background (bars in letterbox mode).
			drawList.AddRectFilled(
				cursor,
				new System.Numerics.Vector2(cursor.X + regionW, cursor.Y + regionH),
				ImGuiApi.ColorConvertFloat4ToU32(new System.Numerics.Vector4(0.1f, 0.1f, 0.1f, 1f)));

			if (textureSource != null
				&& textureSource.IsValid
				&& textureSource.TextureId != IntPtr.Zero)
			{
				ImGuiApi.SetCursorScreenPos(
					new System.Numerics.Vector2(cursor.X + drawX, cursor.Y + drawY));

				ImGuiApi.Image(
					textureSource.TextureId,
					new System.Numerics.Vector2(drawW, drawH),
					new System.Numerics.Vector2(uvX, uvY),
					new System.Numerics.Vector2(uvX + uvW, uvY + uvH));

				// Reserve the full region regardless of fit.
				ImGuiApi.SetCursorScreenPos(cursor);

				ImGuiApi.Dummy(new System.Numerics.Vector2(regionW, regionH));
			}
			else
			{
				DrawCenteredMessage(
					drawList,
					cursor,
					regionW,
					regionH,
					DiagnoseNoVideo());

				ImGuiApi.Dummy(new System.Numerics.Vector2(regionW, regionH));
			}
		}

		/// <summary>
		/// Produces a human-readable reason the video area shows a placeholder,
		/// so a "no video" report names the failing link instead of a generic message.
		/// </summary>
		private string DiagnoseNoVideo()
		{
			if (textureSource == null)
				return "No video loaded (no texture source)";

			if (player.State == EVideoPlayerState.Uninitialized
				|| player.State == EVideoPlayerState.Idle)
				return "No video loaded";

			if (player.State == EVideoPlayerState.Loading)
				return "Loading…";

			if (player.State == EVideoPlayerState.Failed)
				return "Load failed — see status line";

			if (player.VideoWidth <= 0 || player.VideoHeight <= 0)
				return "Waiting for video dimensions…";

			if (player.FrameNumber == 0)
				return "Waiting for first frame…";

			if (!textureSource.IsValid)
				return "Frame decoded; texture upload pending…";

			if (textureSource.TextureId == IntPtr.Zero)
				return "Frame ready; texture handle is null";

			return "No video loaded";
		}

		private void DrawTransport()
		{
			float buttonSize = 40f;

			bool playing = cachedState == EVideoPlayerState.Playing || cachedState == EVideoPlayerState.Buffering;
			bool paused = cachedState == EVideoPlayerState.Paused;

			// Previous
			if (ImGuiApi.Button("|<<", new System.Numerics.Vector2(buttonSize, buttonSize)))
				Previous();

			ImGuiApi.SameLine();

			// Play/Pause
			string playPauseLabel = playing && !paused ? "||" : " > ";

			if (ImGuiApi.Button(playPauseLabel, new System.Numerics.Vector2(buttonSize, buttonSize)))
				TogglePlayPause();

			ImGuiApi.SameLine();

			// Stop
			if (ImGuiApi.Button(" # ", new System.Numerics.Vector2(buttonSize, buttonSize)))
				Stop();

			ImGuiApi.SameLine();

			// Next
			if (ImGuiApi.Button(">>|", new System.Numerics.Vector2(buttonSize, buttonSize)))
				Next();

			ImGuiApi.SameLine(0, 16);

			// Volume
			ImGuiApi.Text("Vol:");

			ImGuiApi.SameLine();

			ImGuiApi.PushItemWidth(100);

			float newVolume = volume;

			if (ImGuiApi.SliderFloat("##volume", ref newVolume, 0f, 1f, $"{(int)(newVolume * 100)}%%"))
			{
				volume = newVolume;

				player.Volume = newVolume;
			}

			if (options.ShowRateControl)
			{
				ImGuiApi.SameLine(0, 16);

				ImGuiApi.Text("Rate:");

				ImGuiApi.SameLine();

				ImGuiApi.PushItemWidth(80);

				float newRate = playbackRate;

				if (ImGuiApi.SliderFloat("##rate", ref newRate, 0.25f, 4f, $"{newRate:F2}x"))
				{
					playbackRate = newRate;

					player.PlaybackRate = newRate;
				}

				ImGuiApi.PopItemWidth();
			}

			ImGuiApi.PopItemWidth();

			// Status text centered on next line.
			string status = cachedState.ToString().ToUpperInvariant();

			ImGuiApi.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.2f, 0.6f, 1.0f, 1.0f));

			float textWidth = ImGuiApi.CalcTextSize(status).X;

			float availWidth = ImGuiApi.GetContentRegionAvail().X;

			if (availWidth > textWidth)
				ImGuiApi.SetCursorPosX(ImGuiApi.GetCursorPosX() + (availWidth - textWidth) * 0.5f);

			ImGuiApi.Text(status);

			ImGuiApi.PopStyleColor();
		}

		private void DrawProgressBar()
		{
			float currentTime = (float)player.Position.TotalSeconds;
			float totalDuration = (float)player.Duration.TotalSeconds;

			ImGuiApi.Text(FormatTime(currentTime));

			ImGuiApi.SameLine();

			ImGuiApi.PushItemWidth(ImGuiApi.GetContentRegionAvail().X - 60);

			float newPosition = currentTime;

			if (ImGuiApi.SliderFloat("##progressbar", ref newPosition, 0f, totalDuration, string.Empty))
			{
				if (Math.Abs(newPosition - currentTime) > 0.01f)
					player.Seek(TimeSpan.FromSeconds(newPosition));
			}

			ImGuiApi.PopItemWidth();

			ImGuiApi.SameLine();

			ImGuiApi.Text(FormatTime(totalDuration));
		}

		private void DrawViewRow()
		{
			ImGuiApi.Text("View:");

			ImGuiApi.SameLine();

			// Fit mode selector.
			ImGuiApi.Text("Fit:");

			ImGuiApi.SameLine();

			int fitIndex = (int)FitMode;

			string[] fitNames = { "Letterbox", "Stretch", "Crop" };

			ImGuiApi.SetNextItemWidth(120);

			if (ImGuiApi.Combo("##fitmode", ref fitIndex, fitNames, fitNames.Length))
				FitMode = (EVideoFitMode)fitIndex;

			ImGuiApi.SameLine();

			bool looping = player.IsLooping;

			if (ImGuiApi.Checkbox("Loop", ref looping))
				player.IsLooping = looping;
		}

		private void DrawTrackSelectors()
		{
			// Audio track.
			var audioTracks = player.AudioTracks;

			if (audioTracks != null && audioTracks.Count > 0)
			{
				ImGuiApi.Text("Audio:");

				ImGuiApi.SameLine();

				int current = player.SelectedAudioTrackIndex;

				string[] names = BuildTrackNames(audioTracks);

				ImGuiApi.SetNextItemWidth(180);

				if (ImGuiApi.Combo("##audiotrack", ref current, names, names.Length))
					player.SelectedAudioTrackIndex = current;

				ImGuiApi.SameLine();
			}

			// Subtitle track (with explicit Off entry = -1).
			var subTracks = player.SubtitleTracks;

			if (subTracks != null && subTracks.Count > 0)
			{
				ImGuiApi.Text("Subs:");

				ImGuiApi.SameLine();

				int current = player.SelectedSubtitleTrackIndex + 1; // shift: index 0 = Off

				string[] names = new string[subTracks.Count + 1];

				names[0] = "Off";

				for (int i = 0; i < subTracks.Count; i++)
					names[i + 1] = string.IsNullOrEmpty(subTracks[i].Label) ? $"Track {i + 1}" : subTracks[i].Label;

				ImGuiApi.SetNextItemWidth(180);

				if (ImGuiApi.Combo("##subtrack", ref current, names, names.Length))
					player.SelectedSubtitleTrackIndex = current - 1;
			}
		}

		private void DrawPlaylist()
		{
			ImGuiApi.Text($"Playlist ({playlist.Count} videos):");

			ImGuiApi.BeginChild("##playlistregion", new System.Numerics.Vector2(-1, 120));

			if (playlist.Count == 0)
			{
				ImGuiApi.TextDisabled("No videos loaded");

				ImGuiApi.TextDisabled(options.OpenFileCallback != null
					? "Use 'Load Video File' to add videos"
					: "File loading unavailable in this host");
			}
			else
			{
				for (int i = 0; i < playlist.Count; i++)
				{
					bool isSelected = i == playlist.CurrentIndex;

					if (isSelected)
						ImGuiApi.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.2f, 0.6f, 1.0f, 1.0f));

					string label = $"{i + 1:D2}. {Path.GetFileName(playlist[i].Uri)}";

					if (ImGuiApi.Selectable(label, isSelected, ImGuiSelectableFlags.AllowDoubleClick))
					{
						if (ImGuiApi.IsMouseDoubleClicked(ImGuiMouseButton.Left))
							PlayAt(i);
					}

					if (isSelected)
						ImGuiApi.PopStyleColor();
				}
			}

			ImGuiApi.EndChild();
		}

		private void DrawLoadButton()
		{
			bool canOpen = options.OpenFileCallback != null;

			if (!canOpen)
			{
				ImGuiApi.BeginDisabled();
			}

			if (ImGuiApi.Button("[Load Video File]", new System.Numerics.Vector2(-1, 30)))
			{
				string path = options.OpenFileCallback?.Invoke();

				if (!string.IsNullOrEmpty(path))
					LoadPath(path);
			}

			if (!canOpen)
			{
				ImGuiApi.EndDisabled();

				if (ImGuiApi.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
					ImGuiApi.SetTooltip("File loading is unavailable in this host");
			}
		}

		private void DrawStatusLine()
		{
			if (textureSource != null && textureSource.IsValid)
			{
				ImGuiApi.Text($"Resolution: {textureSource.Width}x{textureSource.Height}");

				ImGuiApi.SameLine();

				float aspect = textureSource.Height > 0
					? (float)textureSource.Width / textureSource.Height
					: VideoFitUtility.DefaultAspect;

				ImGuiApi.Text($"| Aspect: {aspect:F2}");

				ImGuiApi.SameLine();
			}

			ImGuiApi.TextDisabled($"Status: {statusMessage}");
		}

		#endregion

		#region Actions

		private void TogglePlayPause()
		{
			switch (cachedState)
			{
				case EVideoPlayerState.Ready:
				case EVideoPlayerState.Paused:
					player.Play();
					break;

				case EVideoPlayerState.Playing:
				case EVideoPlayerState.Buffering:
					player.Pause();
					break;
			}
		}

		private void Stop()
		{
			player.Stop();
		}

		private void Previous()
		{
			if (playlist == null || playlist.Count == 0)
				return;

			int index = playlist.MovePrevious();

			if (index >= 0)
				LoadPlaylistCurrent();
		}

		private void Next()
		{
			if (playlist == null || playlist.Count == 0)
				return;

			int index = playlist.MoveNext();

			if (index >= 0)
				LoadPlaylistCurrent();
		}

		private void PlayAt(int index)
		{
			if (playlist == null)
				return;

			playlist.Select(index);

			LoadPlaylistCurrent();
		}

		private void LoadPlaylistCurrent()
		{
			bool wasPlaying = cachedState == EVideoPlayerState.Playing
				|| cachedState == EVideoPlayerState.Buffering;

			LoadSource(playlist.Current, playWhenReady: wasPlaying);
		}

		private void LoadPath(string path)
		{
			var source = VideoSource.FromUri(path);

			playlist?.Add(source);

			LoadSource(source, playWhenReady: true);
		}

		private void LoadSource(VideoSource source, bool playWhenReady)
		{
			// Fire-and-forget with error capture: load faults surface via
			// ErrorOccurred; Loaded triggers Play when requested.
			async void LoadAndMaybePlay()
			{
				try
				{
					await player.LoadAsync(source);

					if (playWhenReady)
						player.Play();
				}
				catch (Exception ex)
				{
					statusMessage = $"Load failed: {ex.Message}";
				}
			}

			LoadAndMaybePlay();
		}

		#endregion

		#region Event handlers (cached display state)

		private void OnStateChanged(object sender, VideoPlayerStateChangedEventArgs e)
		{
			cachedState = e.NewState;

			statusMessage = e.NewState switch
			{
				EVideoPlayerState.Ready => "Ready",
				EVideoPlayerState.Playing => "Playing",
				EVideoPlayerState.Paused => "Paused",
				EVideoPlayerState.Buffering => "Buffering…",
				EVideoPlayerState.Loading => "Loading…",
				EVideoPlayerState.Failed => "Failed",
				_ => statusMessage,
			};
		}

		private void OnErrorOccurred(object sender, VideoPlayerErrorEventArgs e)
		{
			errorMessage = e.Message;

			statusMessage = e.IsFatal ? $"Error: {e.Message}" : e.Message;
		}

		private void OnLoaded(object sender, VideoLoadedEventArgs e)
		{
			statusMessage = $"Loaded: {Path.GetFileName(e.Source.Uri)}";

			errorMessage = null;
		}

		private void OnEndReached(object sender, EventArgs e)
		{
			if (!player.IsLooping)
				statusMessage = "Ended";
		}

		#endregion

		#region Helpers

		private static string[] BuildTrackNames(System.Collections.Generic.IReadOnlyList<TrackInfo> tracks)
		{
			string[] names = new string[tracks.Count];

			for (int i = 0; i < tracks.Count; i++)
				names[i] = string.IsNullOrEmpty(tracks[i].Label) ? $"Track {i + 1}" : tracks[i].Label;

			return names;
		}

		private static void DrawCenteredMessage(
			ImDrawListPtr drawList,
			System.Numerics.Vector2 origin,
			float width,
			float height,
			string message)
		{
			float textWidth = ImGuiApi.CalcTextSize(message).X;

			drawList.AddText(
				new System.Numerics.Vector2(
					origin.X + (width / 2) - (textWidth / 2),
					origin.Y + (height / 2) - 10),
				ImGuiApi.ColorConvertFloat4ToU32(new System.Numerics.Vector4(0.5f, 0.5f, 0.5f, 1f)),
				message);
		}

		private static string FormatTime(float seconds)
		{
			int minutes = (int)(seconds / 60f);

			int secs = (int)(seconds % 60f);

			return $"{minutes:D2}:{secs:D2}";
		}

		#endregion
	}
}
