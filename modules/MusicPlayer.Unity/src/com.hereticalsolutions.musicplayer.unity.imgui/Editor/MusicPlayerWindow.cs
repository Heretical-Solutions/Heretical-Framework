using System;
using System.IO;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.MusicPlayer.Audio;
using UnityEditor;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.MusicPlayer.Editor
{
	/// <summary>
	/// Editor window for the music player.
	/// </summary>
	public class MusicPlayerWindow
		: EditorWindow
	{
		// Audio player instance
		private static IAudioPlayer audioPlayer;

		private static ILogger logger;

		// UI state
		private string currentFile = "No file loaded";

		private string statusMessage = "Ready";

		private bool isPlaying = false;

		private bool isPaused = false;

		private float playbackPosition = 0f;

		private float volume = 1.0f;

		private Vector2 scrollPosition;

		// Winamp-style frequency visualization settings
		private const int FREQUENCYBARCOUNT = 24;      // Number of bars to display (classic Winamp used 16-32)

		private const float BARWIDTH = 12f;             // Width of each bar

		private const float BARSPACING = 2f;            // Spacing between bars

		private const float BARMAXHEIGHT = 150f;       // Maximum height for bars

		private const float PEAKFALLOFFRATE = 0.05f;   // How fast peaks fall

		// Store the peak values for each frequency bar
		private readonly float[] peakValues = new float[FREQUENCYBARCOUNT];

		private readonly float[] barValues = new float[FREQUENCYBARCOUNT];  // Current bar heights

		// private float[] previousBarValues = new float[FREQUENCY_BAR_COUNT];  // Previous frame values for smoothing

		// Custom GUI styling
		private GUIStyle titleStyle;

		private GUIStyle statusStyle;

		private GUIStyle timeStyle;

		private GUIStyle sliderThumbStyle;

		// Time display format
		private static string FormatTime(float seconds)
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(seconds);

			return string.Format(
				"{0:D2}:{1:D2}", timeSpan.Minutes, timeSpan.Seconds);
		}

		/// <summary>
		/// Opens the music player window.
		/// </summary>
		[MenuItem("Tools/Heretical Solutions/Music Player/Music Player")]
		public static void ShowWindow()
		{
			MusicPlayerWindow window = GetWindow<MusicPlayerWindow>("Music Player");

			window.minSize = new Vector2(
				640,
				480);

			window.Show();
		}

		/// <summary>
		/// Initialize the window.
		/// </summary>
		private void OnEnable()
		{
			// Initialize audio player if needed
			if (audioPlayer == null)
			{
				LoggerFactory loggerFactory = new LoggerFactory();

				LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

				logger = loggerBuilder.BuildDefaultUnityLogger(GetType());

				audioPlayer = new AudioPlayerOpenALSoft(
					logger);

				if (!audioPlayer.Initialize())
				{
					statusMessage = "Failed to initialize audio player";
				}
			}

			// Initialize bar and peak values
			for (int i = 0; i < FREQUENCYBARCOUNT; i++)
			{
				peakValues[i] = 0f;

				barValues[i] = 0f;

				// previousBarValues[i] = 0f;
			}

			// Register for editor update
			EditorApplication.update += OnEditorUpdate;
		}

		/// <summary>
		/// Clean up resources.
		/// </summary>
		private void OnDisable()
		{
			// Unregister from editor update
			EditorApplication.update -= OnEditorUpdate;

			// Dispose audio player resources
			((IDisposable)audioPlayer)?.Dispose();

			audioPlayer = null;
		}

		/// <summary>
		/// Editor update event.
		/// </summary>
		private void OnEditorUpdate()
		{
			if (audioPlayer == null)
			{
				return;
			}

			// Update playback position and UI
			if (isPlaying
				&& !isPaused)
			{
				playbackPosition = audioPlayer.CurrentPosition;

				// Update frequency data while playing - this is critical!
				// It triggers the sampling of PCM data at the current playback position
				audioPlayer.UpdateFrequencyData();

				// Then update our visualization
				UpdateFrequencyBars();

				Repaint();
			}
			else if (audioPlayer.IsPlaying != isPlaying
				|| audioPlayer.IsPaused != isPaused)
			{
				// Update UI state if the audio player state changed externally
				isPlaying = audioPlayer.IsPlaying;

				isPaused = audioPlayer.IsPaused;

				Repaint();
			}
		}

		/// <summary>
		/// Update the frequency bar values.
		/// </summary>
		private void UpdateFrequencyBars()
		{
			if (audioPlayer == null)
			{
				return;
			}

			float[] frequencyData = audioPlayer.FFTData;

			if (frequencyData == null
				|| frequencyData.Length == 0)
			{
				for (int i = 0; i < FREQUENCYBARCOUNT; i++)
				{
					barValues[i] = 0f;

					peakValues[i] = 0f;
				}

				return;
			}

			// Store the previous frame's values for smoothing

			// System.Array.Copy(
			//    barValues,
			//    previousBarValues,
			//    barValues.Length);

			// Map the frequency data to our bar count using a logarithmic scale
			for (int i = 0; i < FREQUENCYBARCOUNT; i++)
			{
				float t = i / (float)(FREQUENCYBARCOUNT - 1);

				int dataIndex = Mathf.FloorToInt(
					t * (frequencyData.Length - 1));

				// Get value from frequency data (ensure we're in bounds)
				float value = dataIndex < frequencyData.Length
					? frequencyData[dataIndex]
					: 0f;

				barValues[i] = value;

				// Update peak values
				if (barValues[i] > peakValues[i])
				{
					peakValues[i] = barValues[i]; // Peak jumps immediately up
				}
				else
				{
					peakValues[i] -= PEAKFALLOFFRATE * Time.deltaTime * 60; // Peak falls slowly
				}

				// Ensure peak doesn't go below the current bar or below zero
				peakValues[i] = Mathf.Max(
					peakValues[i],
					barValues[i],
					0f);
			}
		}

		/// <summary>
		/// Draw the window UI.
		/// </summary>
		private void OnGUI()
		{
			InitializeGUIStyles();

			using var scrollView = new EditorGUILayout.ScrollViewScope(scrollPosition);

			scrollPosition = scrollView.scrollPosition;

			DrawHeader();

			DrawFrequencyVisualizer();

			DrawPlaybackControls();

			DrawTimeControls();

			DrawVolumeControls();

			DrawFileControls();

			DrawStatusBar();
		}

		/// <summary>
		/// Initialize custom GUI styles.
		/// </summary>
		private void InitializeGUIStyles()
		{
			titleStyle ??= new GUIStyle(EditorStyles.boldLabel)
				{
					fontSize = 16,
					alignment = TextAnchor.MiddleCenter,
					margin = new RectOffset(
						0,
						0,
						10,
						10),
				};

			if (statusStyle == null)
			{
				statusStyle = new GUIStyle(EditorStyles.label)
				{
					fontSize = 10,
					alignment = TextAnchor.LowerLeft,
				};

				statusStyle
					.normal
					.textColor = Color.gray;
			}

			if (timeStyle == null)
			{
				timeStyle = new GUIStyle(EditorStyles.label)
				{
					alignment = TextAnchor.MiddleCenter,
					fontSize = 12,
				};

				timeStyle
					.normal
					.textColor = Color.white;
			}

			sliderThumbStyle ??= new GUIStyle(GUI
				.skin
				.horizontalSliderThumb)
				{
					fixedWidth = 15,
					fixedHeight = 15,
				};
		}

		/// <summary>
		/// Draw the window header.
		/// </summary>
		private void DrawHeader()
		{
			EditorGUILayout.Space(10);

			EditorGUILayout.LabelField(
				"Unity Music Player",
				titleStyle);

			EditorGUILayout.Space(5);

			EditorGUILayout.LabelField(
				string.IsNullOrEmpty(currentFile) ? "No file loaded" : Path.GetFileName(currentFile),
				EditorStyles.boldLabel);

			EditorGUILayout.Space(10);
		}

		/// <summary>
		/// Draw the frequency visualizer using Winamp-style bars.
		/// </summary>
		private void DrawFrequencyVisualizer()
		{
			EditorGUILayout.LabelField(
				"Frequency Spectrum",
				EditorStyles.boldLabel);

			// Reserve space for the visualizer
			Rect visualizerRect = EditorGUILayout.GetControlRect(
				false,
				BARMAXHEIGHT + 10);

			// Apply padding to the visualization area (reduced from 5px to 2px for tighter fit)
			Rect barAreaRect = new Rect(
				visualizerRect.x + 2,
				visualizerRect.y,
				visualizerRect.width - 4,
				BARMAXHEIGHT);

			if (Event
				.current
				.type == EventType.Repaint)
			{
				// Draw background
				EditorGUI.DrawRect(
					barAreaRect,
					new Color(
						0.1f,
						0.1f,
						0.1f,
						1f));

				// Dynamically calculate bar width based on available space
				// This ensures bars fill the visualization area with minimal empty space
				float availableWidth = barAreaRect.width;

				float dynamicBarWidth = (availableWidth - (BARSPACING * (FREQUENCYBARCOUNT - 1))) / FREQUENCYBARCOUNT;

				// Ensure bar width is at least 2 pixels
				dynamicBarWidth = System.Math.Max(
					dynamicBarWidth,
					2f);

				// Start from the left edge with minimal padding
				float startX = barAreaRect.x;

				// Draw each frequency bar
				for (int i = 0; i < FREQUENCYBARCOUNT; i++)
				{
					float height = barValues[i] * BARMAXHEIGHT;

					float x = startX + (i * (dynamicBarWidth + BARSPACING));

					// Bar rectangle
					Rect barRect = new Rect(
						x,
						barAreaRect.y + BARMAXHEIGHT - height,
						dynamicBarWidth,
						height);

					// Peak marker rectangle
					float peakHeight = peakValues[i] * BARMAXHEIGHT;

					Rect peakRect = new Rect(
						x,
						barAreaRect.y + BARMAXHEIGHT - peakHeight,
						dynamicBarWidth,
						2f);

					// Get color based on bar height - classic Winamp green to red gradient
					Color barColor;

					if (barValues[i] < 0.33f)
					{
						barColor = Color.green;
					}
					else if (barValues[i] < 0.66f)
					{
						barColor = Color.yellow;
					}
					else
					{
						barColor = Color.red;
					}

					// Draw the bar segments (classic Winamp style had segments)
					float segmentHeight = 2f;

					float segmentSpacing = 1f;

					int segmentsCount = (int)System.Math.Floor(height / (segmentHeight + segmentSpacing));

					for (int j = 0; j < segmentsCount; j++)
					{
						float segmentY = barAreaRect.y + BARMAXHEIGHT - ((j + 1) * (segmentHeight + segmentSpacing)) + segmentSpacing;

						Rect segmentRect = new Rect(
							x,
							segmentY,
							dynamicBarWidth,
							segmentHeight);

						EditorGUI.DrawRect(
							segmentRect,
							barColor);
					}

					// Draw peak in white
					EditorGUI.DrawRect(
						peakRect,
						Color.white);
				}
			}

			EditorGUILayout.Space(10);
		}

		/// <summary>
		/// Draw playback controls (play/pause/stop).
		/// </summary>
		private void DrawPlaybackControls()
		{
			EditorGUILayout.BeginHorizontal();

			GUILayout.FlexibleSpace();

			// Play/Pause button
			string playPauseText = isPaused ? "▶ Resume" : (isPlaying ? "❚❚ Pause" : "▶ Play");

			if (GUILayout.Button(
				playPauseText,
				GUILayout.Width(100),
				GUILayout.Height(30)))
			{
				if (isPlaying
					&& !isPaused)
				{
					audioPlayer.Pause();

					isPaused = true;
				}
				else
				{
					audioPlayer.Play();

					isPlaying = true;

					isPaused = false;
				}
			}

			// Stop button
			if (GUILayout.Button(
				"■ Stop",
				GUILayout.Width(100),
				GUILayout.Height(30)))
			{
				audioPlayer.Stop();

				isPlaying = false;

				isPaused = false;

				playbackPosition = 0f;
			}

			// Restart button
			if (GUILayout.Button(
				"⟲ Restart",
				GUILayout.Width(100),
				GUILayout.Height(30)))
			{
				if (isPlaying
					|| isPaused)
				{
					audioPlayer.SeekTo(0f);

					playbackPosition = 0f;

					if (isPaused)
					{
						audioPlayer.Play();

						isPaused = false;
					}
				}
			}

			GUILayout.FlexibleSpace();

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(10);
		}

		/// <summary>
		/// Draw time controls (seekbar and time display).
		/// </summary>
		private void DrawTimeControls()
		{
			// Time display
			EditorGUILayout.BeginHorizontal();

			EditorGUILayout.LabelField(
				FormatTime(playbackPosition),
				timeStyle,
				GUILayout.Width(50));

			// Seek slider
			float totalDuration = audioPlayer?.TotalDuration ?? 0f;

			float newPosition = GUILayout.HorizontalSlider(
				playbackPosition,
				0f,
				totalDuration);

			// Apply position change if the user dragged the slider
			if (Mathf.Abs(newPosition - playbackPosition) > 0.01f)
			{
				playbackPosition = newPosition;

				audioPlayer?.SeekTo(playbackPosition);
			}

			EditorGUILayout.LabelField(
				FormatTime(totalDuration),
				timeStyle,
				GUILayout.Width(50));

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(10);
		}

		/// <summary>
		/// Draw volume controls.
		/// </summary>
		private void DrawVolumeControls()
		{
			EditorGUILayout.BeginHorizontal();

			EditorGUILayout.LabelField(
				"Volume",
				GUILayout.Width(60));

			// Volume slider
			float newVolume = GUILayout.HorizontalSlider(
				volume,
				0f,
				1f);

			if (Mathf.Abs(newVolume - volume) > 0.01f)
			{
				volume = newVolume;

				if (audioPlayer != null)
				{
					audioPlayer.Volume = volume;
				}
			}

			// Volume percentage display
			EditorGUILayout.LabelField(
				$"{Mathf.RoundToInt(volume * 100)}%",
				GUILayout.Width(40));

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space(15);
		}

		/// <summary>
		/// Draw file controls (open/close).
		/// </summary>
		private void DrawFileControls()
		{
			EditorGUILayout.BeginHorizontal();

			GUILayout.FlexibleSpace();

			// Open file button
			if (GUILayout.Button(
				"Open Audio File",
				GUILayout.Width(120),
				GUILayout.Height(25)))
			{
				// Force stop any current playback first
				if (audioPlayer != null
					&& audioPlayer.IsPlaying)
				{
					audioPlayer.Stop();

					isPlaying = false;

					isPaused = false;
				}

				string path = EditorUtility.OpenFilePanelWithFilters(
					"Select Audio File",
					string.Empty,
					new string[] { "Audio Files", "mp3,wav,ogg", "All Files", "*" });

				if (!string.IsNullOrEmpty(path))
				{
					// Make sure we cleanly stop any previous audio
					// currentFile = "";
					// playbackPosition = 0f;

					// Load the new file with a small delay to ensure everything is reset

					// EditorApplication.delayCall += () => {
					//    LoadAudioFile(path);
					// };
					LoadAudioFile(path);
				}
			}

			GUILayout.FlexibleSpace();

			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// Draw status bar at the bottom.
		/// </summary>
		private void DrawStatusBar()
		{
			EditorGUILayout.Space(20);

			EditorGUILayout.LabelField(
				statusMessage,
				statusStyle);
		}

		/// <summary>
		/// Load an audio file.
		/// </summary>
		/// <param name="path">Path to the audio file.</param>
		private void LoadAudioFile(string path)
		{
			if (audioPlayer == null)
			{
				statusMessage = "Audio player not initialized";

				return;
			}

			// Store for post-load comparison
			string oldFile = currentFile;

			// Reset current file and UI state immediately
			currentFile = string.Empty;

			isPlaying = false;

			isPaused = false;

			playbackPosition = 0f;

			// Always stop current playback before loading new file
			audioPlayer.Stop();

			// Reset frequency visualization
			for (int i = 0; i < FREQUENCYBARCOUNT; i++)
			{
				barValues[i] = 0f;

				peakValues[i] = 0f;

				// previousBarValues[i] = 0f;
			}

			statusMessage = $"Loading audio file: {Path.GetFileName(path)}";

			// Add a small delay before loading to ensure complete cleanup
			EditorApplication.delayCall += () =>
				{
				// Double-check we've stopped
				audioPlayer.Stop();

				bool success = audioPlayer.LoadAudioFile(path);

				if (success)
				{
					currentFile = path;

					statusMessage = $"Loaded: {Path.GetFileName(path)}";

					// Ensure UI is updated
					Repaint();

					// Log success for debugging
					logger
						.Prepare(
							GetType(),
							ESeverity.INFO)
						.Log(
							$"Successfully loaded new file: {path}. Old file was: {oldFile}");
				}
				else
				{
					statusMessage = $"Failed to load: {Path.GetFileName(path)}";

					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							$"Failed to load audio file: {path}");
				}
			};

			Repaint();
		}
	}
}
