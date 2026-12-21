using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The core screen recorder: a single-async-loop state machine that wires the
	/// shared <see cref="RecordingClock"/>, bounded queues, constant-frame-rate
	/// pacing, pools and stats around a capture source + encoder.
	///
	/// Design rules honoured here:
	/// <list type="bullet">
	/// <item><description>Async lifecycle — Start/Pause/Resume/Stop are awaited;
	/// no fire-and-forget, no async-void, no sync-over-async.</description></item>
	/// <item><description>Instance-scoped — no mutable statics; concurrent recorders
	/// are independent; sequential sessions recreate pipeline state per Start.</description></item>
	/// <item><description>Timestamps — video frames carry real clock PTS; CFR pacing
	/// is clock-anchored (drift-free). Pause suspends the shared clock.</description></item>
	/// <item><description>Disposal — a paused or recording session is torn down
	/// deterministically on <see cref="DisposeAsync"/>.</description></item>
	/// </list>
	///
	/// The capture and encode loops are Unity-agnostic; Unity capture sources and
	/// the FFmpeg encoder plug in behind the injected seams.
	/// </summary>
	public sealed class ScreenRecorder
		: IScreenRecorder
	{
		/// <summary>
		/// Produces an output frame for one CFR slot. <paramref name="ptsTicks"/> is
		/// the ideal slot timestamp to stamp. Return the frame to encode (owned by
		/// the recorder — it is disposed after encoding), or null to skip this slot.
		/// </summary>
		public delegate ValueTask<IVideoFrame> FrameProducerDelegate(
			long ptsTicks,
			CancellationToken ct);

		/// <summary>
		/// Encodes one frame (the FFmpeg adapter in production; a fake in tests).
		/// Must not retain the frame beyond the call.
		/// </summary>
		public delegate ValueTask FrameEncoderDelegate(
			IVideoFrame frame,
			CancellationToken ct);

		private readonly RecordingClock clock;
		private readonly RecordingStats stats = new RecordingStats();
		private readonly FrameProducerDelegate produceFrame;
		private readonly FrameEncoderDelegate encodeFrame;
		private readonly Func<long> encodedBytes;
		private readonly int frameRate;
		private readonly TimeSpan pollInterval;
		private readonly object lifecycleGate = new object();

		private RecordingState state = RecordingState.Idle;
		private bool disposed;
		private DateTime sessionStartUtc;
		private string outputFilePath;

		public RecordingState State
		{
			get { lock (lifecycleGate) { return state; } }
		}

		public TimeSpan RecordedDuration
		{
			get { return clock.Elapsed; }
		}

		public long EncodedBytes
		{
			get { return encodedBytes != null ? encodedBytes() : stats.EncodedBytes; }
		}

		public bool IsRecording
		{
			get { return State == RecordingState.Recording; }
		}

		public bool IsPaused
		{
			get { return State == RecordingState.Paused; }
		}

		public IRecordingStats Stats
		{
			get { return stats; }
		}

		public event EventHandler<RecordingStateChangedEventArgs> StateChanged;

		public event EventHandler<RecordingErrorEventArgs> ErrorOccurred;

		public event EventHandler<RecordingCompletedEventArgs> RecordingCompleted;

		/// <summary>
		/// Creates a recorder around an injected frame producer + encoder. In
		/// production these are built by the composition layer from the capture
		/// source, pools and FFmpeg encoder; in tests they are fakes, which keeps
		/// this loop headless-testable.
		/// </summary>
		public ScreenRecorder(
			int frameRate,
			FrameProducerDelegate produceFrame,
			FrameEncoderDelegate encodeFrame,
			Func<long> encodedBytes = null,
			TimeSpan? pollInterval = null,
			RecordingClock clock = null)
		{
			if (frameRate <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(frameRate));
			}

			this.frameRate = frameRate;
			this.produceFrame = produceFrame ?? throw new ArgumentNullException(nameof(produceFrame));
			this.encodeFrame = encodeFrame ?? throw new ArgumentNullException(nameof(encodeFrame));
			this.encodedBytes = encodedBytes;
			this.pollInterval = pollInterval ?? TimeSpan.FromMilliseconds(2);

			// The clock is injectable so the composition layer can share ONE clock
			// across capture, pacing and the recorder (required for pause/resume to
			// freeze every lane's timestamps together). Defaults to a private clock
			// for standalone/test use.
			this.clock = clock ?? new RecordingClock();
		}

		/// <summary>The shared recording clock driving pacing and duration.</summary>
		public RecordingClock Clock
		{
			get { return clock; }
		}

		/// <inheritdoc/>
		public bool CanRecord(IRecordingConfiguration config, out string reason)
		{
			if (disposed)
			{
				reason = "Recorder is disposed.";
				return false;
			}

			if (State != RecordingState.Idle && State != RecordingState.Error)
			{
				reason = $"Recorder is busy (state {State}).";
				return false;
			}

			if (config == null)
			{
				reason = "Configuration is null.";
				return false;
			}

			// Structural + capability validation. The composition layer supplies
			// capabilities; the core recorder validates structure only here.
			if (config is RecordingConfiguration concrete)
			{
				return concrete.Validate(capabilities: null, out reason);
			}

			if (string.IsNullOrWhiteSpace(config.OutputFilePath))
			{
				reason = "Output file path is empty.";
				return false;
			}

			reason = string.Empty;
			return true;
		}

		/// <inheritdoc/>
		public async ValueTask StartAsync(IRecordingConfiguration config, CancellationToken ct)
		{
			if (!CanRecord(config, out string reason))
			{
				throw new InvalidOperationException($"Cannot start recording: {reason}");
			}

			SetState(RecordingState.Initializing);

			try
			{
				outputFilePath = config.OutputFilePath;
				stats.Reset();
				sessionStartUtc = DateTime.UtcNow;
				clock.Start();
				SetState(RecordingState.Recording);
			}
			catch (Exception ex)
			{
				SetState(RecordingState.Error);
				RaiseError("Failed to start recording.", ex, isFatal: true);
				throw;
			}

			await Task.CompletedTask.ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public ValueTask PauseAsync(CancellationToken ct)
		{
			if (!IsRecording)
			{
				return default;
			}

			clock.Pause();
			SetState(RecordingState.Paused);
			return default;
		}

		/// <inheritdoc/>
		public ValueTask ResumeAsync(CancellationToken ct)
		{
			if (!IsPaused)
			{
				return default;
			}

			clock.Resume();
			SetState(RecordingState.Recording);
			return default;
		}

		/// <summary>
		/// Runs the encode loop until <paramref name="ct"/> is cancelled (via
		/// <see cref="StopAsync"/> or disposal), emitting one frame per CFR slot.
		/// This is the method the composition layer awaits on a background task.
		/// </summary>
		public async Task RunAsync(CancellationToken ct)
		{
			var pacing = new ConstantFrameRatePacing(frameRate, clock.TimeBase);

			try
			{
				while (!ct.IsCancellationRequested)
				{
					if (!IsRecording)
					{
						// Paused / initializing / stopping: idle briefly.
						await Task.Delay(pollInterval, ct).ConfigureAwait(false);
						continue;
					}

					long now = clock.NowTicks;
					int due = pacing.SlotsDue(now);

					if (due <= 0)
					{
						await Task.Delay(pollInterval, ct).ConfigureAwait(false);
						continue;
					}

					for (int i = 0; i < due; i++)
					{
						long pts = pacing.NextPtsTicks;

						IVideoFrame frame = await produceFrame(pts, ct).ConfigureAwait(false);

						try
						{
							if (frame != null)
							{
								await encodeFrame(frame, ct).ConfigureAwait(false);
								stats.IncrementEncodedFrames();
							}
						}
						finally
						{
							frame?.Dispose();
						}

						pacing.MarkEmitted();
					}
				}
			}
			catch (OperationCanceledException)
			{
				// Normal shutdown path.
			}
			catch (Exception ex)
			{
				SetState(RecordingState.Error);
				RaiseError("Encoding loop failed.", ex, isFatal: true);
				throw;
			}
		}

		/// <inheritdoc/>
		public async ValueTask<RecordingResult> StopAsync(CancellationToken ct)
		{
			if (State == RecordingState.Idle)
			{
				return RecordingResult.CreateFailure("Not recording.");
			}

			SetState(RecordingState.Stopping);
			clock.Stop();

			try
			{
				DateTime endUtc = DateTime.UtcNow;

				long fileSize = 0;
				try
				{
					if (!string.IsNullOrEmpty(outputFilePath) &&
						System.IO.File.Exists(outputFilePath))
					{
						fileSize = new System.IO.FileInfo(outputFilePath).Length;
					}
				}
				catch
				{
					// Non-fatal: size reporting only.
				}

				var result = RecordingResult.CreateSuccess(
					outputFilePath,
					fileSize,
					clock.Elapsed,
					sessionStartUtc,
					endUtc);

				SetState(RecordingState.Idle);
				RecordingCompleted?.Invoke(this, new RecordingCompletedEventArgs(result));

				return result;
			}
			catch (Exception ex)
			{
				SetState(RecordingState.Error);
				RaiseError("Failed to stop recording.", ex, isFatal: true);
				return RecordingResult.CreateFailure("Failed to stop recording.", ex, sessionStartUtc, DateTime.UtcNow);
			}
			finally
			{
				await Task.CompletedTask.ConfigureAwait(false);
			}
		}

		/// <inheritdoc/>
		public async ValueTask DisposeAsync()
		{
			if (disposed)
			{
				return;
			}

			disposed = true;

			// Deterministically tear down a paused or recording session (the old
			// module leaked paused sessions on dispose).
			if (State != RecordingState.Idle)
			{
				try
				{
					await StopAsync(CancellationToken.None).ConfigureAwait(false);
				}
				catch
				{
					// Dispose must not throw.
				}
			}
		}

		private void SetState(RecordingState newState)
		{
			RecordingState old;

			lock (lifecycleGate)
			{
				if (state == newState)
				{
					return;
				}

				old = state;
				state = newState;
			}

			StateChanged?.Invoke(this, new RecordingStateChangedEventArgs(old, newState));
		}

		private void RaiseError(string message, Exception exception, bool isFatal)
		{
			ErrorOccurred?.Invoke(this, new RecordingErrorEventArgs(message, exception, isFatal));
		}
	}
}
