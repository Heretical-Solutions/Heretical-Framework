using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using HereticalSolutions.ScreenRecording.Audio;
using HereticalSolutions.ScreenRecording.Capture;
using HereticalSolutions.ScreenRecording.Encoder.FFmpeg;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Composition root for a real (video-only) recording pipeline: wires a capture
	/// source, the shared clock, a bounded frame queue, CFR pacing with duplication,
	/// and the FFmpeg encoder around the core <see cref="ScreenRecorder"/>.
	///
	/// Pump the capture from the main thread via <see cref="PumpMainThread"/> (editor
	/// update in EditMode, end-of-frame coroutine in PlayMode). Encoding runs on a
	/// background task started by <see cref="StartAsync"/>. Instance-scoped; supports
	/// sequential sessions.
	/// </summary>
	public sealed class ScreenRecorderComposer
		: IAsyncDisposable
	{
	private readonly ICaptureSource captureSource;
		private readonly IAudioSource audioSource; // null for video-only
		private readonly FramePool framePool;
		private readonly AudioBufferPool audioBufferPool;
		private readonly RecordingClock clock;
		private readonly RecordingStats stats = new RecordingStats();
		private readonly object lastFrameGate = new object();

		private FFmpegVideoEncoder encoder;
		private ScreenRecorder recorder;
		private BoundedQueue<IVideoFrame> frameQueue;
		private BoundedQueue<IAudioBuffer> audioQueue;
		private IVideoFrame lastFrame;
		private CancellationTokenSource encodeCts;
		private Task encodeTask;
		private CancellationTokenSource audioCts;
		private Task audioTask;
		private bool started;
		private bool stopping;
		private bool disposed;

		public ScreenRecorder Recorder
		{
			get { return recorder; }
		}

		/// <summary>The capture source feeding this composer (for pump/access).</summary>
		public ICaptureSource CaptureSource
		{
			get { return captureSource; }
		}

		public IRecordingStats Stats
		{
			get { return stats; }
		}

		public RecordingClock Clock
		{
			get { return clock; }
		}

		/// <summary>
		/// Creates a composer with an externally supplied capture source. The capture
		/// source should be built with the <b>same</b> <see cref="RecordingClock"/> the
		/// composer exposes via <see cref="Clock"/> — use <see cref="CreateDefault"/> so
		/// capture and pacing share one clock (otherwise their timestamps diverge).
		/// </summary>
		/// <summary>
		/// Creates a composer with externally supplied sources. The sources should be
		/// built with the <b>same</b> <see cref="RecordingClock"/> the composer exposes
		/// via <see cref="Clock"/> — use <see cref="CreateDefault"/> so all lanes share
		/// one clock (otherwise their timestamps diverge). Pass a null
		/// <paramref name="audioSource"/> for video-only.
		/// </summary>
		public ScreenRecorderComposer(
			ICaptureSource captureSource,
			FramePool framePool,
			IAudioSource audioSource = null,
			AudioBufferPool audioBufferPool = null)
		{
			this.captureSource = captureSource ?? throw new ArgumentNullException(nameof(captureSource));
			this.framePool = framePool ?? throw new ArgumentNullException(nameof(framePool));
			this.audioSource = audioSource;
			this.audioBufferPool = audioBufferPool;
			this.clock = new RecordingClock();
		}

		/// <summary>
		/// Creates a composer with an <see cref="AsyncGpuReadbackCaptureSource"/> built
		/// internally against the shared clock and pool, so capture and pacing use the
		/// same time source by construction.
		/// </summary>
		public static ScreenRecorderComposer CreateDefault()
		{
			var framePool = new FramePool();
			var clock = new RecordingClock();
			var capture = new AsyncGpuReadbackCaptureSource(framePool, clock);

			return new ScreenRecorderComposer(capture, framePool, clock);
		}

		/// <summary>
		/// Creates a composer with both video capture and the AudioRenderer final-mix
		/// audio source, all sharing one clock. Use for <see cref="RecordingMode.VideoAudio"/>.
		/// </summary>
		public static ScreenRecorderComposer CreateWithAudio()
		{
			var framePool = new FramePool();
			var audioPool = new AudioBufferPool();
			var clock = new RecordingClock();
			var capture = new AsyncGpuReadbackCaptureSource(framePool, clock);
			var audio = new AudioRendererCaptureSource(audioPool, clock);

			return new ScreenRecorderComposer(capture, framePool, clock, audio, audioPool);
		}

		// Internal ctor that lets the factories inject a shared clock.
		private ScreenRecorderComposer(
			ICaptureSource captureSource,
			FramePool framePool,
			RecordingClock sharedClock,
			IAudioSource audioSource = null,
			AudioBufferPool audioBufferPool = null)
		{
			this.captureSource = captureSource;
			this.framePool = framePool;
			this.clock = sharedClock;
			this.audioSource = audioSource;
			this.audioBufferPool = audioBufferPool;
		}

		/// <summary>Initializes the pipeline and starts capture + the encode loop.</summary>
		public async Task StartAsync(IRecordingConfiguration config, CancellationToken ct)
		{
			ThrowIfDisposed();

			if (started)
			{
				throw new InvalidOperationException("Already started.");
			}

			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			stats.Reset();

			// Resolve the output path up front and rebuild the config with the absolute
			// path, so the encoder writes there AND the result reports the real location.
			string resolvedOutputPath = ResolveOutputPath(config.OutputFilePath);

			config = new RecordingConfiguration(
				resolvedOutputPath,
				config.Mode,
				config.Video,
				config.Audio,
				config.Encoder);

			bool withAudio = config.Mode == RecordingMode.VideoAudio;

			if (withAudio && audioSource == null)
			{
				throw new InvalidOperationException(
					"RecordingMode.VideoAudio requires an IAudioSource; use CreateWithAudio().");
			}

			frameQueue = new BoundedQueue<IVideoFrame>(
				capacity: 8,
				overflowPolicy: BoundedQueueOverflowPolicy.DropOldest,
				onDropped: () => stats.IncrementDroppedFrames(),
				onCountChanged: c => stats.SetQueuedFrames(c));

			if (withAudio)
			{
				audioQueue = new BoundedQueue<IAudioBuffer>(
					capacity: 32,
					overflowPolicy: BoundedQueueOverflowPolicy.DropOldest,
					onDropped: null,
					onCountChanged: null);
			}

			var encConfig = new EncoderConfig(
				config.Video.Resolution.Width,
				config.Video.Resolution.Height,
				config.Video.FrameRate,
				config.Video.Codec,
				config.Encoder.PixelFormat,
				config.Encoder.Bitrate,
				config.Encoder.UseConstantQuality,
				config.Encoder.Quality);

			encoder = new FFmpegVideoEncoder(config.OutputFilePath);

			if (withAudio)
			{
				var audioEncConfig = new AudioEncoderConfig(
					config.Audio.SampleRate,
					config.Audio.Channels,
					config.Audio.Codec,
					config.Audio.Bitrate);

				await encoder.InitializeAsync(encConfig, audioEncConfig, ct);
			}
			else
			{
				await encoder.InitializeAsync(encConfig, ct);
			}

			await captureSource.InitializeAsync(config.Video, ct);
			captureSource.FrameReady += OnCaptureFrame;

			if (withAudio)
			{
				await audioSource.InitializeAsync(config.Audio, ct);
				audioSource.BufferReady += OnAudioBuffer;
			}

			recorder = new ScreenRecorder(
				config.Video.FrameRate,
				produceFrame: ProduceFrameAsync,
				encodeFrame: EncodeFrameAsync,
				encodedBytes: () => stats.EncodedBytes,
				clock: clock); // share ONE clock across capture, pacing and the recorder

			if (!recorder.CanRecord(config, out string reason))
			{
				throw new InvalidOperationException($"Cannot record: {reason}");
			}

			// The recorder owns the shared clock's lifecycle (Start/Pause/Resume/Stop).
			await recorder.StartAsync(config, ct);
			await captureSource.StartCaptureAsync(ct);

			// Video encode loop (pacing).
			encodeCts = new CancellationTokenSource();
			encodeTask = recorder.RunAsync(encodeCts.Token);

			// Audio lane: start capture + drain loop.
			if (withAudio)
			{
				await audioSource.StartCaptureAsync(ct);

				audioCts = new CancellationTokenSource();
				audioTask = RunAudioLoopAsync(audioCts.Token);
			}

			started = true;
		}

		/// <summary>
		/// Pumps both capture sources from the main thread (video + audio), for sources
		/// that implement <see cref="IMainThreadPumped"/>. Call once per editor update
		/// (EditMode) or end-of-frame (PlayMode).
		/// </summary>
		public void PumpMainThread()
		{
			if (captureSource is IMainThreadPumped video && captureSource.IsCapturing)
			{
				video.PumpMainThread();
			}

			if (audioSource is IMainThreadPumped audio && audioSource.IsCapturing)
			{
				audio.PumpMainThread();
			}
		}

		/// <summary>
		/// Pauses recording: freezes the shared clock (so paused wall-time is never
		/// encoded) and stops both capture lanes from producing. Resumable.
		/// </summary>
		public async Task PauseAsync(CancellationToken ct)
		{
			if (!started || recorder == null || !recorder.IsRecording)
			{
				return;
			}

			// Freeze the timeline first, then stop producing frames/buffers.
			await recorder.PauseAsync(ct);
			await captureSource.StopCaptureAsync(ct);

			if (audioSource != null)
			{
				await audioSource.StopCaptureAsync(ct);
			}
		}

		/// <summary>Resumes a paused recording (shared clock continues, capture restarts).</summary>
		public async Task ResumeAsync(CancellationToken ct)
		{
			if (!started || recorder == null || !recorder.IsPaused)
			{
				return;
			}

			await captureSource.StartCaptureAsync(ct);

			if (audioSource != null)
			{
				await audioSource.StartCaptureAsync(ct);
			}

			await recorder.ResumeAsync(ct);
		}

		private void OnCaptureFrame(IVideoFrame frame)
		{
			stats.IncrementCapturedFrames();

			// Ownership: the queue owns the frame (its consumer disposes it after
			// encoding). Duplication reads from the queue's front item rather than
			// holding a separate reference, so no frame is ever disposed twice.
			frameQueue.TryWrite(frame);
		}

		private void OnAudioBuffer(IAudioBuffer buffer)
		{
			stats.IncrementCapturedAudioBuffers();

			audioQueue?.TryWrite(buffer);
		}

		// Audio drain loop: continuously encode queued audio buffers. Runs alongside the
		// video pacing loop; both feed the same muxed encoder, interleaved by shared PTS.
		private async Task RunAudioLoopAsync(CancellationToken ct)
		{
			try
			{
				while (!ct.IsCancellationRequested)
				{
					var read = await audioQueue.ReadAsync(ct);

					if (!read.HasItem)
					{
						break; // queue completed
					}

					IAudioBuffer buffer = read.Item;
					try
					{
						await encoder.EncodeAudioAsync(buffer, ct);
						stats.IncrementEncodedAudioBuffers();
					}
					finally
					{
						buffer.Dispose();
					}
				}
			}
			catch (OperationCanceledException)
			{
				// Normal shutdown.
			}
		}

		// Pacing producer: a fresh queued frame, or duplicate the last encoded one.
		private ValueTask<IVideoFrame> ProduceFrameAsync(long ptsTicks, CancellationToken ct)
		{
			if (TryDequeue(out IVideoFrame fresh))
			{
				// Restamp the fresh frame to its output slot PTS so the encoded timeline
				// is the (monotonic) slot schedule, not the capture-time PTS — a real
				// frame's clock PTS can exceed the slot time and would otherwise break
				// monotonicity for the muxer when a later duplicate slot is emitted.
				if (fresh is PooledFrame pf)
				{
					pf.Restamp(ptsTicks);
				}

				return new ValueTask<IVideoFrame>(fresh);
			}

			// No fresh frame: duplicate the most recently ENCODED frame (retained copy),
			// restamped to this slot, so CFR holds duration. The retained copy is owned
			// by the composer; the duplicate is a fresh pooled frame the caller disposes.
			lock (lastFrameGate)
			{
				if (lastFrame != null)
				{
					stats.IncrementDuplicatedFrames();

					var dup = framePool.Rent(
						lastFrame.Data.Length,
						lastFrame.Width,
						lastFrame.Height,
						lastFrame.Format,
						lastFrame.StrideBytes,
						ptsTicks,
						lastFrame.TimeBase);

					dup.FillFrom(lastFrame.Data.Span);
					return new ValueTask<IVideoFrame>(dup);
				}
			}

			// Nothing encoded yet: skip this slot (recorder tolerates a null frame).
			return new ValueTask<IVideoFrame>((IVideoFrame)null);
		}

		private bool TryDequeue(out IVideoFrame frame)
		{
			// Synchronous, non-blocking dequeue (no ValueTask.Result, which can stall on
			// a synchronization context). Safe because BoundedQueue is thread-safe.
			if (frameQueue == null)
			{
				frame = null;
				return false;
			}

			return frameQueue.TryDequeue(out frame);
		}

		private async ValueTask EncodeFrameAsync(IVideoFrame frame, CancellationToken ct)
		{
			if (frame == null)
			{
				return;
			}

			await encoder.EncodeAsync(frame, ct);
			stats.IncrementEncodedFrames();

			// Retain a copy as the duplication source for future empty slots. The
			// incoming frame is owned/disposed by the recorder loop; we keep our own
			// pooled copy so the duplication source is never the disposed original.
			lock (lastFrameGate)
			{
				lastFrame?.Dispose();

				var retained = framePool.Rent(
					frame.Data.Length,
					frame.Width,
					frame.Height,
					frame.Format,
					frame.StrideBytes,
					frame.PtsTicks,
					frame.TimeBase);

				retained.FillFrom(frame.Data.Span);
				lastFrame = retained;
			}
		}

		/// <summary>Stops capture, drains, finalizes the encoder, returns the result.</summary>
		public async Task<RecordingResult> StopAsync(CancellationToken ct)
		{
			// Guard against concurrent StopAsync calls (repeated Stop presses raced the
			// encode drain + finalize and crashed). Only the first call proceeds.
			if (!started || stopping || recorder == null)
			{
				return RecordingResult.CreateFailure("Not started or already stopping.");
			}

			started = false;
			stopping = true;

			await captureSource.StopCaptureAsync(ct);
			captureSource.FrameReady -= OnCaptureFrame;

			if (audioSource != null)
			{
				await audioSource.StopCaptureAsync(ct);
				audioSource.BufferReady -= OnAudioBuffer;
			}

			// Complete + drain the audio lane (let the loop finish remaining buffers).
			if (audioCts != null)
			{
				audioQueue?.Complete();

				try { await audioTask; }
				catch (OperationCanceledException) { }

				audioCts.Cancel();
				audioCts.Dispose();
				audioCts = null;
				audioTask = null;
			}

			if (encodeCts != null)
			{
				encodeCts.Cancel();

				try { await encodeTask; }
				catch (OperationCanceledException) { }

				encodeCts.Dispose();
				encodeCts = null;
				encodeTask = null;
			}

			if (encoder != null)
			{
				await encoder.FinalizeAsync(ct);
			}

			// The recorder stops the shared clock in StopAsync.
			RecordingResult result = await recorder.StopAsync(ct);

			frameQueue?.Complete();

			lock (lastFrameGate)
			{
				lastFrame?.Dispose();
				lastFrame = null;
			}

			stopping = false;

			return result;
		}

		/// <inheritdoc/>
		public async ValueTask DisposeAsync()
		{
			if (disposed)
			{
				return;
			}

			disposed = true;

			try
			{
				if (started)
				{
					await StopAsync(CancellationToken.None);
				}
			}
			catch
			{
				// Dispose must not throw.
			}

			if (encoder != null)
			{
				await encoder.DisposeAsync();
				encoder = null;
			}

			if (captureSource != null)
			{
				await captureSource.DisposeAsync();
			}

			if (audioSource != null)
			{
				await audioSource.DisposeAsync();
			}

			frameQueue?.Dispose();
			audioQueue?.Dispose();
		}

		/// <summary>
		/// Resolves the configured output path to an absolute, writable path and ensures
		/// its directory exists. Relative paths are placed under
		/// <see cref="Application.persistentDataPath"/> (writable at runtime); absolute
		/// paths are used as-is.
		/// </summary>
		private static string ResolveOutputPath(string configuredPath)
		{
			if (string.IsNullOrWhiteSpace(configuredPath))
			{
				throw new ArgumentException("Output file path is empty.", nameof(configuredPath));
			}

			string path = configuredPath;

			if (!Path.IsPathRooted(path))
			{
				path = Path.Combine(Application.persistentDataPath, path);
			}

			string directory = Path.GetDirectoryName(path);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			return path;
		}

		private void ThrowIfDisposed()
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(ScreenRecorderComposer));
			}
		}
	}
}
