using System;
using System.IO;

using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.MusicPlayer.Audio;

using ImGuiNET;

using UnityEngine;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.MusicPlayer.Unity
{
	/// <summary>
	/// Winamp-style music player UI content (POCO).
	/// Classic music player interface with FFT visualization, playback controls, and playlist.
	/// Now integrated with real IAudioPlayer for actual audio playback.
	/// </summary>
	public class WinampStyleMusicPlayerContent
		: IImGuiWindowDrawable
	{
		private ImGuiIOPtr io;

		// Audio player reference
		private IAudioPlayer audioPlayer;

		// Player state
		private float volume = 0.75f;

		private int currentTrackIndex = 0;

		// FFT visualization
		private float[] fftSmoothed = new float[64];

		private float fftSmoothingFactor = 0.3f;

		// Playlist (file paths)
		private string[] playlistPaths = new string[0];

		// UI state
		private bool showFFT = true;

		private bool showPlaylist = true;

		private bool showEqualizer = false;

		private bool showFullWaveform = false;

		private System.Numerics.Vector4 accentColor = new System.Numerics.Vector4(
			0.0f,
			1.0f,
			0.0f,
			1.0f); // Classic green

		private System.Numerics.Vector4 bgColor = new System.Numerics.Vector4(
			0.1f,
			0.1f,
			0.1f,
			1.0f);

		private string statusMessage = "Ready";

		// Full file waveform (overview)
		private float[] fullWaveformData = null;

		private const int FULLWAVEFORMSAMPLES = 1000;

		private string cachedWaveformFilePath = string.Empty;

		private bool isLoadingWaveform = false;

		private ILogger logger;

		/// <summary>
		/// Initializes a new instance of the <see cref="WinampStyleMusicPlayerContent"/> class.
		/// Constructor with audio player injection.
		/// </summary>
		public WinampStyleMusicPlayerContent(
			IAudioPlayer audioPlayer,
			ImGuiIOPtr io,
			ILogger logger)
		{
			this.audioPlayer = audioPlayer;

			this.io = io;

			this.logger = logger;

			if (audioPlayer != null)
			{
				// Set initial volume
				audioPlayer.Volume = volume;
			}
		}

		#region IImGuiWindowDrawable

		public string WindowTitle => ">>> Winamp Music Player <<<";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.NoCollapse;

		public void Draw(
			EImGuiRenderMode mode)
		{
			// Update audio visualization
			UpdateAudioVisualization();

			// Single unified window
			DrawUnifiedPlayerWindow(
				mode);
		}

		#endregion

		#region IImGuiDrawable

		public void Draw()
		{
			Draw(
				EImGuiRenderMode.DEFAULT);
		}

		#endregion

		private void UpdateAudioVisualization()
		{
			if (audioPlayer == null)
			{
				return;
			}

			// Update frequency data from audio player
			audioPlayer.UpdateFrequencyData();

			float[] frequencyData = audioPlayer.FFTData;

			if (frequencyData == null
				|| frequencyData.Length == 0)
			{
				// Clear visualization if no data
				for (int i = 0; i < fftSmoothed.Length; i++)
				{
					fftSmoothed[i] = Mathf.Lerp(
						fftSmoothed[i],
						0f,
						fftSmoothingFactor);
				}

				return;
			}

			// Map frequency data to our visualization bars
			for (int i = 0; i < fftSmoothed.Length; i++)
			{
				float t = i / (float)(fftSmoothed.Length - 1);

				int dataIndex = Mathf.FloorToInt(t * (frequencyData.Length - 1));

				float targetValue = dataIndex < frequencyData.Length
					? frequencyData[dataIndex]
					: 0f;

				// Smooth the FFT values
				fftSmoothed[i] = Mathf.Lerp(
					fftSmoothed[i],
					targetValue,
					fftSmoothingFactor);
			}
		}

		private void DrawUnifiedPlayerWindow(
			EImGuiRenderMode mode)
		{
			if (mode == EImGuiRenderMode.DEFAULT)
			{
				ImGui.SetNextWindowSize(
					new System.Numerics.Vector2(
						500,
						600),
					ImGuiCond.FirstUseEver);

				// DEFAULT mode: Create window
				ImGui.Begin(
					WindowTitle,
					WindowFlags);
			}

			// Title bar with current track
			ImGui.PushStyleColor(
				ImGuiCol.Text,
				accentColor);

			string displayName = audioPlayer != null
				&& !string.IsNullOrEmpty(audioPlayer.CurrentFilePath)
				? Path.GetFileName(audioPlayer.CurrentFilePath)
				: "No file loaded";

			ImGui.Text($">> {displayName}");

			ImGui.PopStyleColor();

			ImGui.Separator();

			// Playback controls (at top, before progress bar)
			DrawPlaybackControls();

			ImGui.Separator();

			// Progress bar (below controls, full width, draggable)
			DrawProgressBar();

			ImGui.Separator();

			// View toggles
			ImGui.Text("View:");

			ImGui.SameLine();

			ImGui.Checkbox(
				"FFT",
				ref showFFT);

			ImGui.SameLine();

			ImGui.Checkbox(
				"Full Waveform",
				ref showFullWaveform);

			ImGui.SameLine();

			ImGui.Checkbox(
				"Equalizer",
				ref showEqualizer);

			ImGui.SameLine();

			ImGui.Checkbox(
				"Playlist",
				ref showPlaylist);

			ImGui.Separator();

			// FFT Visualization (if enabled)
			if (showFFT)
			{
				DrawFFTVisualization();

				ImGui.Separator();
			}

			// Full Waveform Overview (if enabled)
			if (showFullWaveform)
			{
				DrawFullWaveformVisualization();

				ImGui.Separator();
			}

			// Equalizer (if enabled)
			if (showEqualizer)
			{
				DrawEqualizer();

				ImGui.Separator();
			}

			// Playlist (if enabled)
			if (showPlaylist)
			{
				DrawPlaylistSection();

				ImGui.Separator();
			}

			// File loading and stats at bottom
			if (ImGui.Button(
				"[Load Audio File]",
				new System.Numerics.Vector2(
					-1,
					30)))
			{
				LoadAudioFile();
			}

			ImGui.Separator();

			ImGui.TextDisabled($"Status: {statusMessage}");

			ImGui.SameLine();

			ImGui.TextDisabled($"| FPS: {io.Framerate:F1}");

			if (mode == EImGuiRenderMode.DEFAULT)
			{
				ImGui.End();
			}
		}

		private void DrawProgressBar()
		{
			float currentTime = audioPlayer?.CurrentPosition ?? 0f;

			float totalDuration = audioPlayer?.TotalDuration ?? 0f;

			string currentTimeStr = FormatTime(currentTime);

			string totalTimeStr = FormatTime(totalDuration);

			// Time labels
			ImGui.Text($"{currentTimeStr}");

			ImGui.SameLine();

			// Progress slider (draggable, full width)
			ImGui.PushItemWidth(ImGui
				.GetContentRegionAvail()
				.X - 60);

			float newPosition = currentTime;

			bool sliderChanged = ImGui.SliderFloat(
				"##progressbar",
				ref newPosition,
				0f,
				totalDuration,
				string.Empty);

			bool sliderActive = ImGui.IsItemActive(); // Check if slider is being dragged

			if (sliderChanged)
			{
				// User is seeking
				if (audioPlayer != null
					&& Mathf.Abs(newPosition - currentTime) > 0.01f)
				{
					audioPlayer.SeekTo(newPosition);

					// Force update visualization even if paused/stopped
					if (!audioPlayer.IsPlaying
						|| audioPlayer.IsPaused)
					{
						audioPlayer.UpdateFrequencyData();
					}
				}
			}

			// Update visualization while actively dragging
			if (sliderActive
				&& audioPlayer != null)
			{
				audioPlayer.UpdateFrequencyData();
			}

			ImGui.PopItemWidth();

			ImGui.SameLine();

			ImGui.Text($"{totalTimeStr}");
		}

		private void DrawFFTVisualization()
		{
			ImGui.Text("Spectrum Analyzer:");

			var drawList = ImGui.GetWindowDrawList();

			var cursorPos = ImGui.GetCursorScreenPos();

			var regionAvail = ImGui.GetContentRegionAvail();

			float width = regionAvail.X;

			float height = 80f;

			float barWidth = width / fftSmoothed.Length;

			// Background
			drawList.AddRectFilled(
				cursorPos,
				new System.Numerics.Vector2(
					cursorPos.X + width,
					cursorPos.Y + height),
				ImGui.ColorConvertFloat4ToU32(bgColor));

			// Draw FFT bars
			for (int i = 0; i < fftSmoothed.Length; i++)
			{
				float barHeight = fftSmoothed[i] * height;

				float x = cursorPos.X + (i * barWidth);

				float y = cursorPos.Y + height - barHeight;

				// Color gradient from green to yellow to red
				System.Numerics.Vector4 barColor;

				if (fftSmoothed[i] < 0.5f)
				{
					barColor = new System.Numerics.Vector4(
						0f,
						1f,
						0f,
						1f); // Green
				}
				else if (fftSmoothed[i] < 0.8f)
				{
					barColor = new System.Numerics.Vector4(
						1f,
						1f,
						0f,
						1f); // Yellow
				}
				else
				{
					barColor = new System.Numerics.Vector4(
						1f,
						0f,
						0f,
						1f); // Red
				}

				drawList.AddRectFilled(
					new System.Numerics.Vector2(
						x,
						y),
					new System.Numerics.Vector2(
						x + barWidth - 1,
						cursorPos.Y + height),
					ImGui.ColorConvertFloat4ToU32(barColor));
			}

			// Dummy to reserve space
			ImGui.Dummy(new System.Numerics.Vector2(
				width,
				height));
		}

		private void DrawPlaybackControls()
		{
			float buttonSize = 40f;

			float spacing = 8f;

			bool isPlaying = audioPlayer?.IsPlaying ?? false;

			bool isPaused = audioPlayer?.IsPaused ?? false;

			// Center the controls
			float controlsWidth = (buttonSize * 4) + (spacing * 3) + 150; // buttons + volume slider

			float availWidth = ImGui
				.GetContentRegionAvail()
				.X;

			if (availWidth > controlsWidth)
			{
				ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ((availWidth - controlsWidth) * 0.5f));
			}

			// Previous button - using |◄◄ symbol
			if (ImGui.Button(
				"|<<",
				new System.Numerics.Vector2(
					buttonSize,
					buttonSize)))
			{
				PreviousTrack();
			}

			ImGui.SameLine(
				0,
				spacing);

			// Play/Pause button - using ► or || symbols
			string playPauseLabel = isPlaying
				? (isPaused
				? " > "
				: "||")
				: " > ";

			if (ImGui.Button(
				playPauseLabel,
				new System.Numerics.Vector2(
					buttonSize,
					buttonSize)))
			{
				TogglePlayPause();
			}

			ImGui.SameLine(
				0,
				spacing);

			// Stop button - using solid square [■]
			if (ImGui.Button(
				" # ",
				new System.Numerics.Vector2(
					buttonSize,
					buttonSize)))
			{
				Stop();
			}

			ImGui.SameLine(
				0,
				spacing);

			// Next button - using ►►| symbol
			if (ImGui.Button(
				">>|",
				new System.Numerics.Vector2(
					buttonSize,
					buttonSize)))
			{
				NextTrack();
			}

			ImGui.SameLine(
				0,
				spacing * 2);

			// Volume control (inline with controls)
			ImGui.Text("Vol:");

			ImGui.SameLine();

			ImGui.PushItemWidth(100);

			float newVolume = volume;

			if (ImGui.SliderFloat(
				"##volume",
				ref newVolume,
				0f,
				1f,
				$"{(int)(newVolume * 100)}%%"))
			{
				volume = newVolume;

				if (audioPlayer != null)
				{
					audioPlayer.Volume = volume;
				}
			}

			ImGui.PopItemWidth();

			// Status text on next line
			string status = isPlaying
				? (isPaused
				? "PAUSED"
				: "PLAYING")
				: "STOPPED";

			ImGui.PushStyleColor(
				ImGuiCol.Text,
				accentColor);

			float textWidth = ImGui
				.CalcTextSize(status)
				.X;

			ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ((ImGui
				.GetContentRegionAvail()
				.X - textWidth) * 0.5f));

			ImGui.Text(status);

			ImGui.PopStyleColor();
		}

		private void DrawPlaylistSection()
		{
			ImGui.Text($"Playlist ({playlistPaths.Length} tracks):");

			// Scrollable region for playlist
			ImGui.BeginChild(
				"##playlistregion",
				new System.Numerics.Vector2(
					-1,
					120));

			if (playlistPaths.Length == 0)
			{
				ImGui.TextDisabled("No tracks loaded");

				ImGui.TextDisabled("Use 'Load Audio File' button to add tracks");
			}
			else
			{
				for (int i = 0; i < playlistPaths.Length; i++)
				{
					string currentFile = audioPlayer?.CurrentFilePath ?? string.Empty;

					bool isSelected = !string.IsNullOrEmpty(currentFile)
						&& currentFile == playlistPaths[i];

					if (isSelected)
					{
						ImGui.PushStyleColor(
							ImGuiCol.Text,
							accentColor);
					}

					string label = $"{i + 1:D2}. {Path.GetFileName(playlistPaths[i])}";

					if (ImGui.Selectable(
						label,
						isSelected,
						ImGuiSelectableFlags.AllowDoubleClick))
					{
						if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
						{
							PlayTrack(i);
						}
					}

					if (isSelected)
					{
						ImGui.PopStyleColor();
					}
				}
			}

			ImGui.EndChild();
		}

		private void DrawEqualizer()
		{
			ImGui.Text("Equalizer (Visual only):");

			string[] bandLabels = { "60", "170", "310", "600", "1k", "3k", "6k", "12k", "14k", "16k" };

			float[] bandValues = { 0.5f, 0.6f, 0.4f, 0.5f, 0.7f, 0.6f, 0.5f, 0.4f, 0.5f, 0.5f };

			// Draw vertical bars from left to right
			var drawList = ImGui.GetWindowDrawList();

			var cursorPos = ImGui.GetCursorScreenPos();

			float regionWidth = ImGui
				.GetContentRegionAvail()
				.X;

			float barHeight = 100f;

			float barWidth = (regionWidth - ((bandLabels.Length - 1) * 4)) / bandLabels.Length; // 4px spacing

			// Background
			drawList.AddRectFilled(
				cursorPos,
				new System.Numerics.Vector2(
					cursorPos.X + regionWidth,
					cursorPos.Y + barHeight + 20),
				ImGui.ColorConvertFloat4ToU32(bgColor));

			// Draw each EQ bar (vertical, from left to right)
			for (int i = 0; i < bandLabels.Length; i++)
			{
				float x = cursorPos.X + (i * (barWidth + 4));

				float centerY = cursorPos.Y + (barHeight / 2);

				float halfBarHeight = (bandValues[i] - 0.5f) * barHeight;

				System.Numerics.Vector4 barColor = new System.Numerics.Vector4(
					0.0f,
					0.8f,
					0.0f,
					1.0f); // Green

				// Draw bar from center
				if (halfBarHeight > 0)
				{
					drawList.AddRectFilled(
						new System.Numerics.Vector2(
							x,
							centerY - halfBarHeight),
						new System.Numerics.Vector2(
							x + barWidth,
							centerY),
						ImGui.ColorConvertFloat4ToU32(barColor));
				}
				else if (halfBarHeight < 0)
				{
					drawList.AddRectFilled(
						new System.Numerics.Vector2(
							x,
							centerY),
						new System.Numerics.Vector2(
							x + barWidth,
							centerY - halfBarHeight),
						ImGui.ColorConvertFloat4ToU32(barColor));
				}

				// Center line
				drawList.AddLine(
					new System.Numerics.Vector2(
						cursorPos.X,
						centerY),
					new System.Numerics.Vector2(
						cursorPos.X + regionWidth,
						centerY),
					ImGui.ColorConvertFloat4ToU32(new System.Numerics.Vector4(
						0.5f,
						0.5f,
						0.5f,
						1.0f)));

				// Label below
				float labelX = x + (barWidth / 2) - (ImGui
					.CalcTextSize(bandLabels[i])
					.X / 2);

				drawList.AddText(
					new System.Numerics.Vector2(
						labelX,
						cursorPos.Y + barHeight + 5),
					ImGui.ColorConvertFloat4ToU32(new System.Numerics.Vector4(
						0.7f,
						0.7f,
						0.7f,
						1.0f)),
					bandLabels[i]);
			}

			ImGui.Dummy(new System.Numerics.Vector2(
				regionWidth,
				barHeight + 20));
		}

		private void DrawFullWaveformVisualization()
		{
			ImGui.Text("Full Track Waveform:");

			// Generate full waveform if needed
			if (fullWaveformData == null
				|| cachedWaveformFilePath != (audioPlayer?.CurrentFilePath ?? string.Empty))
			{
				GenerateFullWaveform();
			}

			var drawList = ImGui.GetWindowDrawList();

			var cursorPos = ImGui.GetCursorScreenPos();

			float regionWidth = ImGui
				.GetContentRegionAvail()
				.X;

			float height = 100f;

			float centerY = cursorPos.Y + (height / 2);

			// Background
			drawList.AddRectFilled(
				cursorPos,
				new System.Numerics.Vector2(
					cursorPos.X + regionWidth,
					cursorPos.Y + height),
				ImGui.ColorConvertFloat4ToU32(bgColor));

			// Center line
			drawList.AddLine(
				new System.Numerics.Vector2(
					cursorPos.X,
					centerY),
				new System.Numerics.Vector2(
					cursorPos.X + regionWidth,
					centerY),
				ImGui.ColorConvertFloat4ToU32(new System.Numerics.Vector4(
					0.3f,
					0.3f,
					0.3f,
					1.0f)),
				1.0f);

			// Draw full waveform (both positive and negative)
			if (fullWaveformData != null
				&& fullWaveformData.Length > 1)
			{
				float stepX = regionWidth / (fullWaveformData.Length - 1);

				System.Numerics.Vector4 waveColor = new System.Numerics.Vector4(
					0.0f,
					0.8f,
					0.0f,
					1.0f);

				for (int i = 0; i < fullWaveformData.Length; i++)
				{
					float x = cursorPos.X + (i * stepX);

					float amplitude = fullWaveformData[i] * (height / 2) * 0.9f;

					// Draw vertical bar from center extending both up and down
					// This creates the symmetric waveform like Unity's editor
					drawList.AddLine(
						new System.Numerics.Vector2(
							x,
							centerY - amplitude),
						new System.Numerics.Vector2(
							x,
							centerY + amplitude),
						ImGui.ColorConvertFloat4ToU32(waveColor),
						Mathf.Max(
							1.0f,
							stepX * 0.9f));
				}
			}
			else
			{
				// No waveform data or loading
				string message = isLoadingWaveform
					? "Loading waveform..."
					: "No audio loaded";

				float textWidth = ImGui
					.CalcTextSize(message)
					.X;

				drawList.AddText(
					new System.Numerics.Vector2(
						cursorPos.X + (regionWidth / 2) - (textWidth / 2),
						centerY - 10),
					ImGui.ColorConvertFloat4ToU32(new System.Numerics.Vector4(
						0.5f,
						0.5f,
						0.5f,
						1.0f)),
					message);
			}

			// Draw playback position indicator
			float currentTime = audioPlayer?.CurrentPosition ?? 0f;

			float totalDuration = audioPlayer?.TotalDuration ?? 1f;

			if (totalDuration > 0)
			{
				float progress = currentTime / totalDuration;

				float posX = cursorPos.X + (progress * regionWidth);

				// Playback position line
				drawList.AddLine(
					new System.Numerics.Vector2(
						posX,
						cursorPos.Y),
					new System.Numerics.Vector2(
						posX,
						cursorPos.Y + height),
					ImGui.ColorConvertFloat4ToU32(accentColor),
					2.0f);

				// Playhead triangle at top
				drawList.AddTriangleFilled(
					new System.Numerics.Vector2(
						posX - 5,
						cursorPos.Y),
					new System.Numerics.Vector2(
						posX + 5,
						cursorPos.Y),
					new System.Numerics.Vector2(
						posX,
						cursorPos.Y + 8),
					ImGui.ColorConvertFloat4ToU32(accentColor));
			}

			// Make it interactive - click to seek
			ImGui.SetCursorScreenPos(cursorPos);

			ImGui.InvisibleButton(
				"##fullwaveform",
				new System.Numerics.Vector2(
					regionWidth,
					height));

			if (ImGui.IsItemClicked())
			{
				var mousePos = ImGui.GetMousePos();

				float clickX = mousePos.X - cursorPos.X;

				float clickProgress = Mathf.Clamp01(clickX / regionWidth);

				float seekTime = clickProgress * (audioPlayer?.TotalDuration ?? 0f);

				audioPlayer?.SeekTo(seekTime);
			}

			// Show tooltip with time on hover
			if (ImGui.IsItemHovered())
			{
				var mousePos = ImGui.GetMousePos();

				float hoverX = mousePos.X - cursorPos.X;

				float hoverProgress = Mathf.Clamp01(hoverX / regionWidth);

				float hoverTime = hoverProgress * (audioPlayer?.TotalDuration ?? 0f);

				ImGui.SetTooltip(FormatTime(hoverTime));
			}
		}

		private void GenerateFullWaveform()
		{
			string currentFile = audioPlayer?.CurrentFilePath ?? string.Empty;

			if (string.IsNullOrEmpty(currentFile))
			{
				fullWaveformData = null;

				cachedWaveformFilePath = string.Empty;

				isLoadingWaveform = false;

				return;
			}

			// Cache the file path
			cachedWaveformFilePath = currentFile;

			isLoadingWaveform = true;

			// Use IAudioPlayer's GetFullWaveformData method instead of loading AudioClip
			try
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Generating waveform for: {Path.GetFileName(currentFile)}");

				// Request waveform data from the audio player
				fullWaveformData = audioPlayer.GetWaveformData(FULLWAVEFORMSAMPLES);

				if (fullWaveformData != null
					&& fullWaveformData.Length > 0)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"Waveform generated with {fullWaveformData.Length} points via IAudioPlayer");
				}
				else
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.WARNING)
						.LogWarning("Failed to get waveform from audio player, using empty waveform");

					fullWaveformData = new float[FULLWAVEFORMSAMPLES];
				}
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Failed to generate waveform: {ex.Message}\n{ex.StackTrace}");

				fullWaveformData = new float[FULLWAVEFORMSAMPLES];
			}
			finally
			{
				isLoadingWaveform = false;
			}
		}

		// Playback control methods
		private void TogglePlayPause()
		{
			if (audioPlayer == null)
			{
				return;
			}

			if (!audioPlayer.IsPlaying)
			{
				audioPlayer.Play();

				statusMessage = "Playing";

				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log("Playing");
			}
			else
			{
				if (audioPlayer.IsPaused)
				{
					audioPlayer.Play();

					statusMessage = "Resumed";

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log("Resumed");
				}
				else
				{
					audioPlayer.Pause();

					statusMessage = "Paused";

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log("Paused");
				}
			}
		}

		private void Stop()
		{
			if (audioPlayer == null)
			{
				return;
			}

			audioPlayer.Stop();

			statusMessage = "Stopped";

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log("Stopped");
		}

		private void PreviousTrack()
		{
			if (playlistPaths.Length == 0)
			{
				return;
			}

			currentTrackIndex--;

			if (currentTrackIndex < 0)
			{
				currentTrackIndex = playlistPaths.Length - 1;
			}

			PlayTrack(currentTrackIndex);
		}

		private void NextTrack()
		{
			if (playlistPaths.Length == 0)
			{
				return;
			}

			currentTrackIndex = (currentTrackIndex + 1) % playlistPaths.Length;

			PlayTrack(currentTrackIndex);
		}

		private void PlayTrack(int index)
		{
			if (audioPlayer == null
				|| playlistPaths.Length == 0
				|| index < 0
				|| index >= playlistPaths.Length)
			{
				return;
			}

			currentTrackIndex = index;

			bool wasPlaying = audioPlayer.IsPlaying;

			audioPlayer.Stop();

			if (audioPlayer.LoadAudioFile(playlistPaths[index]))
			{
				// Invalidate cached waveform so it regenerates for new track
				cachedWaveformFilePath = string.Empty;

				fullWaveformData = null;

				statusMessage = $"Loaded: {Path.GetFileName(playlistPaths[index])}";

				if (wasPlaying)
				{
					audioPlayer.Play();

					statusMessage = $"Playing: {Path.GetFileName(playlistPaths[index])}";
				}

				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Playing track: {playlistPaths[index]}");
			}
			else
			{
				statusMessage = $"Failed to load: {Path.GetFileName(playlistPaths[index])}";

				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Failed to load track: {playlistPaths[index]}");
			}
		}

		private void LoadAudioFile()
		{
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters(
                "Select Audio File",
                "",
                new string[] { "Audio Files", "mp3,wav,ogg", "All Files", "*" });

            if (!string.IsNullOrEmpty(path) && audioPlayer != null)
            {
                audioPlayer.Stop();

                if (audioPlayer.LoadAudioFile(path))
                {
                    // Invalidate cached waveform for new file
                    cachedWaveformFilePath = "";
                    fullWaveformData = null;

                    // Add to playlist if not already there
                    bool exists = false;
                    for (int i = 0; i < playlistPaths.Length; i++)
                    {
                        if (playlistPaths[i] == path)
                        {
                            exists = true;
                            currentTrackIndex = i;
                            break;
                        }
                    }

                    if (!exists)
                    {
                        string[] newPlaylist = new string[playlistPaths.Length + 1];

                        Array.Copy(
                            playlistPaths,
                            newPlaylist,
                            playlistPaths.Length);

                        newPlaylist[playlistPaths.Length] = path;

                        playlistPaths = newPlaylist;

                        currentTrackIndex = playlistPaths.Length - 1;
                    }

                    statusMessage = $"Loaded: {Path.GetFileName(path)}";

                    logger
                        .Prepare(
                            GetType(),
                            ESeverity.VERBOSE)
                        .Log($"Successfully loaded: {path}");
                }
                else
                {
                    statusMessage = $"Failed to load: {Path.GetFileName(path)}";

                    logger
                        .Prepare(
                            GetType(),
                            ESeverity.ERROR)
                        .LogError($"Failed to load: {path}");
                }
            }
#else
			statusMessage = "File loading only available in Editor";

			logger
				.Prepare(
					GetType(),
					ESeverity.WARNING)
				.LogWarning("File loading only available in Editor mode");
#endif
		}

		private string FormatTime(float seconds)
		{
			int minutes = (int)(seconds / 60f);

			int secs = (int)(seconds % 60f);

			return $"{minutes:D2}:{secs:D2}";
		}
	}
}
