using System;
using System.IO;
using HereticalSolutions.Logging;
using ImGuiNET;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.ScreenRecording.UI
{
	/// <summary>
	/// Dear ImGui overlay content for the screen recorder. Drives a
	/// <see cref="ScreenRecorderBehaviour"/> (mode picker, start/stop/pause/resume,
	/// settings) and shows live stats (captured/encoded/dropped/duplicated frames,
	/// real encoded bytes, duration) plus the last completed recording.
	/// </summary>
	public sealed class ScreenRecorderContent
		: HereticalSolutions.DearImGui.Unity.IImGuiWindowDrawable
	{
		private readonly ScreenRecorderBehaviour behaviour;
		private readonly ILogger logger;

		// Settings (edited in the UI, applied on Start).
		private int resolutionWidth = 1280;
		private int resolutionHeight = 720;
		private int frameRate = 30;
		private int codecIndex = 0; // 0=VP9, 1=AV1, 2=H264
		private bool recordAudio = false;
		private string outputFilePath = "recordings/recording.mkv";

		// Last completed recording.
		private string lastFile = string.Empty;
		private long lastFileSizeBytes;
		private TimeSpan lastFileDuration;

		private string statusMessage = "Ready";
		private float recordingPulse;

		private static readonly string[] CodecNames = { "VP9", "AV1", "H.264" };

		private static readonly System.Numerics.Vector4 RecordingColor = new System.Numerics.Vector4(1f, 0.2f, 0.2f, 1f);
		private static readonly System.Numerics.Vector4 ReadyColor = new System.Numerics.Vector4(0.2f, 1f, 0.2f, 1f);
		private static readonly System.Numerics.Vector4 PausedColor = new System.Numerics.Vector4(1f, 0.8f, 0.2f, 1f);

		public ScreenRecorderContent(ScreenRecorderBehaviour behaviour, ILogger logger = null)
		{
			this.behaviour = behaviour ?? throw new ArgumentNullException(nameof(behaviour));
			this.logger = logger;

			behaviour.OnRecordingCompleted += OnRecordingCompleted;
		}

		public void Dispose()
		{
			if (behaviour != null)
			{
				behaviour.OnRecordingCompleted -= OnRecordingCompleted;
			}
		}

		public string WindowTitle => "Screen Recorder";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.NoCollapse;

		public void Draw(HereticalSolutions.DearImGui.Unity.EImGuiRenderMode mode)
		{
			DrawWindow();
		}

		public void Draw()
		{
			DrawWindow();
		}

		private void DrawWindow()
		{
			var state = behaviour.State;
			bool recording = state == RecordingState.Recording;
			bool paused = state == RecordingState.Paused;
			bool busy = state == RecordingState.Initializing || state == RecordingState.Stopping;

			// Status indicator.
			recordingPulse += ImGui.GetIO().DeltaTime * 4f;
			var statusColor = recording ? RecordingColor : paused ? PausedColor : ReadyColor;
			string statusText = recording ? "● RECORDING" : paused ? "❚❚ PAUSED" : "● READY";

			ImGui.PushStyleColor(ImGuiCol.Text, statusColor);
			ImGui.Text(statusText);
			ImGui.PopStyleColor();

			ImGui.SameLine();
			ImGui.TextDisabled($"({state})");

			ImGui.Separator();

			// Settings (disabled while recording).
			ImGui.BeginDisabled(recording || paused || busy);

			ImGui.Text("Output:");
			ImGui.InputText("##path", ref outputFilePath, 256);

			int[] res = { resolutionWidth, resolutionHeight };
			if (ImGui.InputInt2("Resolution", ref res[0]))
			{
				resolutionWidth = System.Math.Max(16, res[0]);
				resolutionHeight = System.Math.Max(16, res[1]);
			}

			ImGui.InputInt("Frame rate", ref frameRate);
			frameRate = System.Math.Clamp(frameRate, 1, 240);

			ImGui.Combo("Codec", ref codecIndex, CodecNames, CodecNames.Length);

			ImGui.Checkbox("Record audio (final mix)", ref recordAudio);

			ImGui.EndDisabled();

			ImGui.Separator();

			// Controls.
			if (!recording && !paused)
			{
				if (ImGui.Button("Start", new System.Numerics.Vector2(100, 0)))
				{
					ApplySettings();
					behaviour.StartRecording();
					statusMessage = "Starting…";
				}
			}
			else
			{
				if (recording)
				{
					if (ImGui.Button("Pause", new System.Numerics.Vector2(70, 0)))
					{
						behaviour.PauseRecording();
					}

					ImGui.SameLine();
				}
				else if (paused)
				{
					if (ImGui.Button("Resume", new System.Numerics.Vector2(70, 0)))
					{
						behaviour.ResumeRecording();
					}

					ImGui.SameLine();
				}

				if (ImGui.Button("Stop", new System.Numerics.Vector2(70, 0)))
				{
					behaviour.StopRecording();
					statusMessage = "Stopping…";
				}
			}

			ImGui.Separator();

			// Live stats.
			var stats = behaviour.Stats;
			if (stats != null)
			{
				ImGui.Text($"Duration: {FormatTime(GetRecordedDuration())}");
				ImGui.Text($"Captured: {stats.CapturedFrames}  Encoded: {stats.EncodedFrames}");
				ImGui.Text($"Duplicated: {stats.DuplicatedFrames}  Dropped: {stats.DroppedFrames}");
				ImGui.Text($"Queued: {stats.QueuedFrames}  Size: {FormatFileSize(stats.EncodedBytes)}");

				if (recordAudio)
				{
					ImGui.Text($"Audio captured: {stats.CapturedAudioBuffers}  encoded: {stats.EncodedAudioBuffers}");
				}
			}

			// Last completed recording.
			if (!string.IsNullOrEmpty(lastFile))
			{
				ImGui.Separator();
				ImGui.TextDisabled("Last recording:");
				ImGui.Text($"  {Path.GetFileName(lastFile)}");
				ImGui.Text($"  {FormatFileSize(lastFileSizeBytes)}  •  {FormatTime(lastFileDuration)}");
			}

			ImGui.Separator();
			ImGui.TextWrapped(statusMessage);
		}

		private TimeSpan GetRecordedDuration()
		{
			try
			{
				return behaviour.Recorder != null ? behaviour.Recorder.RecordedDuration : TimeSpan.Zero;
			}
			catch
			{
				return TimeSpan.Zero;
			}
		}

		private void ApplySettings()
		{
			// Push the UI settings into the behaviour's serialized fields via its API.
			behaviour.Configure(
				outputFilePath,
				recordAudio,
				frameRate,
				resolutionWidth,
				resolutionHeight,
				IndexToCodec(codecIndex));
		}

		private static VideoCodec IndexToCodec(int index)
		{
			switch (index)
			{
				case 1: return VideoCodec.AV1;
				case 2: return VideoCodec.H264;
				case 0:
				default: return VideoCodec.VP9;
			}
		}

		private void OnRecordingCompleted(RecordingResult result)
		{
			lastFile = result.OutputFilePath ?? string.Empty;
			lastFileSizeBytes = result.FileSizeBytes;
			lastFileDuration = result.Duration;

			statusMessage = result.Success
				? $"Saved: {Path.GetFileName(lastFile)}"
				: $"Failed: {result.ErrorMessage}";

			logger?.Log($"[ScreenRecorder.UI] {statusMessage}");
		}

		private static string FormatFileSize(long bytes)
		{
			if (bytes < 1024) return $"{bytes} B";
			if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
			return $"{bytes / (1024.0 * 1024.0):F2} MB";
		}

		private static string FormatTime(TimeSpan t)
		{
			return $"{(int)t.TotalMinutes:D2}:{t.Seconds:D2}.{t.Milliseconds / 100}";
		}
	}
}
