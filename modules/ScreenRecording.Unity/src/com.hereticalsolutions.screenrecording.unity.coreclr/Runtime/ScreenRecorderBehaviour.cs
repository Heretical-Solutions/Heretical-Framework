using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Composition-root <see cref="MonoBehaviour"/> for screen recording. Owns a
	/// <see cref="ScreenRecorderComposer"/> and pumps its capture sources from the
	/// main thread (an end-of-frame coroutine in PlayMode). Drives the async pipeline
	/// via coroutines — no fire-and-forget async-void.
	///
	/// Usage: add to a GameObject, configure, then call StartRecording /
	/// PauseRecording / ResumeRecording / StopRecording. Subscribe to
	/// <see cref="OnRecordingCompleted"/> for the result.
	/// </summary>
	[AddComponentMenu("Screen Recording/Screen Recorder")]
	[DisallowMultipleComponent]
	public sealed class ScreenRecorderBehaviour
		: MonoBehaviour
	{
		[Tooltip("Output file path (including filename and extension, e.g. .mkv).")]
		[SerializeField] private string outputFilePath = "recordings/recording.mkv";

		[Tooltip("Record audio (final mix) alongside video.")]
		[SerializeField] private bool recordAudio = false;

		[Tooltip("Target frame rate.")]
		[SerializeField] private int frameRate = 30;

		[Tooltip("Output resolution width.")]
		[SerializeField] private int width = 1280;

		[Tooltip("Output resolution height.")]
		[SerializeField] private int height = 720;

		[Tooltip("Video codec.")]
		[SerializeField] private VideoCodec codec = VideoCodec.VP9;

		[Tooltip("Start recording automatically on Start().")]
		[SerializeField] private bool recordOnStart = false;

		[Tooltip("Persist across scene loads.")]
		[SerializeField] private bool dontDestroyOnLoad = false;

		[Tooltip("Camera whose view is recorded. Defaults to Camera.main (the player's view).")]
		[SerializeField] private Camera sourceCamera;

		private ScreenRecorderComposer composer;
		private Coroutine pumpCoroutine;

		// Guards against concurrent Start/Stop (repeated Stop presses crashed Unity).
		private bool starting;
		private bool stopping;

		/// <summary>Raised when a recording completes (after StopRecording).</summary>
		public event Action<RecordingResult> OnRecordingCompleted;

		/// <summary>Live telemetry for the current/last session.</summary>
		public IRecordingStats Stats => composer?.Stats;

		/// <summary>Current recorder state.</summary>
		public RecordingState State => composer?.Recorder?.State ?? RecordingState.Idle;

		public bool IsRecording => State == RecordingState.Recording;

		public bool IsPaused => State == RecordingState.Paused;

		/// <summary>The underlying recorder (null until a recording starts).</summary>
		public IScreenRecorder Recorder => composer?.Recorder;

		/// <summary>Recorded (unpaused) duration of the current session.</summary>
		public TimeSpan RecordedDuration => composer?.Recorder?.RecordedDuration ?? TimeSpan.Zero;

		/// <summary>
		/// Applies recording configuration (used by the UI before StartRecording).
		/// </summary>
		public void Configure(
			string outputPath,
			bool withAudio,
			int fps,
			int resWidth,
			int resHeight,
			VideoCodec videoCodec)
		{
			outputFilePath = outputPath;
			recordAudio = withAudio;
			frameRate = fps;
			width = resWidth;
			height = resHeight;
			codec = videoCodec;
		}

		private void Awake()
		{
			if (dontDestroyOnLoad)
			{
				DontDestroyOnLoad(gameObject);
			}
		}

		private void Start()
		{
			if (recordOnStart)
			{
				StartRecording();
			}
		}

		/// <summary>Starts recording. Safe to call again only after StopRecording completes.</summary>
		public void StartRecording()
		{
			if (composer != null || starting || stopping)
			{
				return; // already recording or mid-transition — ignore
			}

			StartCoroutine(StartRoutine());
		}

		public void PauseRecording()
		{
			if (composer != null && IsRecording)
			{
				StartCoroutine(PauseRoutine());
			}
		}

		public void ResumeRecording()
		{
			if (composer != null && IsPaused)
			{
				StartCoroutine(ResumeRoutine());
			}
		}

		/// <summary>Stops recording and finalizes the output file. Idempotent — repeated
		/// presses while stopping are ignored (this was the source of the crash).</summary>
		public void StopRecording()
		{
			if (composer == null || stopping || starting)
			{
				return; // not recording, or already stopping — ignore
			}

			StartCoroutine(StopRoutine());
		}

		private IEnumerator StartRoutine()
		{
			starting = true;

			composer = recordAudio
				? ScreenRecorderComposer.CreateWithAudio()
				: ScreenRecorderComposer.CreateDefault();

			var config = RecordingConfiguration.CreateDefault(
				outputFilePath,
				recordAudio ? RecordingMode.VideoAudio : RecordingMode.VideoOnly);

			config.Video.Resolution = new Resolution(width, height);
			config.Video.FrameRate = frameRate;
			config.Video.Codec = codec;

			if (recordAudio)
			{
				config.Audio.Source = AudioSourceKind.GameAudio;
			}

			// Mirror the player's view: point the capture camera at the source camera
			// (defaults to Camera.main) so the recording shows what the player sees.
			if (composer.CaptureSource is Capture.AsyncGpuReadbackCaptureSource gpu)
			{
				gpu.SetSourceCamera(sourceCamera != null ? sourceCamera : Camera.main);
			}

			var task = composer.StartAsync(config, CancellationToken.None);

			yield return WaitTask(task);

			starting = false;

			if (task.IsFaulted)
			{
				Debug.LogError($"[ScreenRecorder] Failed to start: {task.Exception?.GetBaseException().Message}");
				yield return WaitTask(composer.DisposeAsync().AsTask());
				composer = null;
				yield break;
			}

			// Start the end-of-frame pump.
			pumpCoroutine = StartCoroutine(PumpRoutine());
		}

		private IEnumerator PumpRoutine()
		{
			var wait = new WaitForEndOfFrame();

			while (composer != null && IsRecording)
			{
				yield return wait;
				composer.PumpMainThread();
			}
		}

		private IEnumerator PauseRoutine()
		{
			yield return WaitTask(composer.PauseAsync(CancellationToken.None));
		}

		private IEnumerator ResumeRoutine()
		{
			yield return WaitTask(composer.ResumeAsync(CancellationToken.None));
		}

		private IEnumerator StopRoutine()
		{
			stopping = true;

			if (pumpCoroutine != null)
			{
				StopCoroutine(pumpCoroutine);
				pumpCoroutine = null;
			}

			RecordingResult result = null;

			if (composer != null)
			{
				var task = composer.StopAsync(CancellationToken.None);
				yield return WaitTask(task);

				if (!task.IsFaulted && !task.IsCanceled)
				{
					result = task.Result;
				}
				else if (task.IsFaulted)
				{
					Debug.LogError($"[ScreenRecorder] Stop failed: {task.Exception?.GetBaseException().Message}");
				}

				yield return WaitTask(composer.DisposeAsync().AsTask());
				composer = null;
			}

			stopping = false;

			if (result != null)
			{
				OnRecordingCompleted?.Invoke(result);
			}
		}

		// Yield until a Task completes (drives async pipeline work from a coroutine
		// without async-void or fire-and-forget).
		private static IEnumerator WaitTask(Task task)
		{
			while (!task.IsCompleted)
			{
				yield return null;
			}
		}

		private void OnDestroy()
		{
			// Deterministic teardown if destroyed mid-recording.
			if (composer != null)
			{
				if (pumpCoroutine != null)
				{
					StopCoroutine(pumpCoroutine);
					pumpCoroutine = null;
				}

				// DisposeAsync stops + finalizes; block briefly so the file is valid.
				try
				{
					composer.DisposeAsync().AsTask().Wait(5000);
				}
				catch
				{
					// Teardown must not throw.
				}

				composer = null;
			}
		}
	}
}
