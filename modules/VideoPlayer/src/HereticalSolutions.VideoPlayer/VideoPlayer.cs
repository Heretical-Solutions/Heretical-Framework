using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.VideoPlayer.Internal;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// The video player state machine. Owns all policy (transitions, looping,
	/// reconnect, track selection mapping); the backend is a thin state-unaware
	/// decoder behind <see cref="IVideoPlayerBackend"/>.
	///
	/// The normative transition matrix is documented in
	/// plans/video_player_v2_ARCHITECTURE.md §3. Backend notifications arrive on
	/// arbitrary threads and are marshalled to the owner thread via
	/// <see cref="MainThreadMarshaller"/>; the owner drains them in
	/// <see cref="Pump"/>.
	/// </summary>
	public sealed class VideoPlayer
		: IVideoPlayer
	{
		private readonly VideoPlayerConfiguration configuration;

		private readonly IVideoPlayerBackend backend;

		private readonly MainThreadMarshaller marshaller;

		private readonly FrameRateMeter frameRateMeter;

		private readonly VideoPlayerStatsImpl stats;

		private EVideoPlayerState state = EVideoPlayerState.Uninitialized;

		// Media state.
		private VideoSource? currentSource;

		private TimeSpan duration = TimeSpan.Zero;

		private bool isLooping;

		private float volume = 1f;

		private bool muted;

		private float playbackRate = 1f;

		// Frame state.
		private long frameNumber;

		private bool loopRestartPending;

		// Wall-clock time of the last loop restart command. A backend Stopped
		// arriving within this window is VLC's end-of-finished-pass emission,
		// not a real stop — it is stale and dropped.
		private DateTime lastLoopRestartUtc = DateTime.MinValue;

		private static readonly TimeSpan LoopRestartStaleWindow = TimeSpan.FromMilliseconds(500);

		// Frame storage lives in the backend (the decoder writes it); the core
		// delegates frame copy-out to the backend seam.

		// Tracks.
		private IReadOnlyList<TrackInfo> audioTracks = Array.Empty<TrackInfo>();

		private IReadOnlyList<TrackInfo> subtitleTracks = Array.Empty<TrackInfo>();

		private int selectedAudioTrackIndex = -1;

		private int selectedSubtitleTrackIndex = -1;

		// Load coordination.
		private CancellationTokenSource loadCts;

		private TaskCompletionSource<bool> loadCompletion;

		// Reconnect policy. Fully pump-driven (no fire-and-forget tasks):
		// `Failed` + elapsed backoff → open; the BackendMediaParsed handler
		// completes the reconnect on a later pump.
		private int reconnectAttempts;

		private bool reconnectInFlight;

		private DateTime reconnectNotBefore = DateTime.MinValue;

		// Play-time accounting.
		private DateTime lastPlayTickUtc = DateTime.MinValue;

		private bool disposed;

		public VideoPlayer(
			IVideoPlayerBackend backend,
			VideoPlayerConfiguration configuration)
		{
			if (backend == null)
				throw new ArgumentNullException(nameof(backend));

			if (configuration == null)
				throw new ArgumentNullException(nameof(configuration));

			configuration.Validate();

			this.backend = backend;
			this.configuration = configuration;

			marshaller = new MainThreadMarshaller();

			frameRateMeter = new FrameRateMeter();

			stats = new VideoPlayerStatsImpl(frameRateMeter);

			SubscribeBackend();
		}

		#region IVideoPlayer — state

		public EVideoPlayerState State => state;

		public bool IsPlaying => state == EVideoPlayerState.Playing;

		public bool IsPaused => state == EVideoPlayerState.Paused;

		public string CurrentSource => currentSource?.Uri;

		public TimeSpan Duration => duration;

		public TimeSpan Position
		{
			get
			{
				if (state < EVideoPlayerState.Ready || state >= EVideoPlayerState.Failed)
					return TimeSpan.Zero;

				long ms = backend.GetTime();

				return ms > 0 ? TimeSpan.FromMilliseconds(ms) : TimeSpan.Zero;
			}
		}

		public bool IsSeekable
		{
			get
			{
				return state >= EVideoPlayerState.Ready
					&& state <= EVideoPlayerState.Buffering
					&& duration > TimeSpan.Zero;
			}
		}

		public bool IsLooping
		{
			get => isLooping;
			set => isLooping = value;
		}

		#endregion

		#region IVideoPlayer — video info

		public int VideoWidth { get; private set; }

		public int VideoHeight { get; private set; }

		public float AspectRatio
		{
			get
			{
				if (VideoHeight <= 0)
					return 16f / 9f;

				return (float)VideoWidth / VideoHeight;
			}
		}

		public float FrameRate
		{
			get
			{
				float measured = frameRateMeter.MeasuredRate;

				return measured;
			}
		}

		#endregion

		#region IVideoPlayer — audio

		public float Volume
		{
			get => volume;
			set
			{
				volume = Clamp01(value);

				if (state >= EVideoPlayerState.Idle && state < EVideoPlayerState.Failed)
					backend.SetVolume((int)(volume * 100f));
			}
		}

		public bool Muted
		{
			get => muted;
			set
			{
				muted = value;

				if (state >= EVideoPlayerState.Idle && state < EVideoPlayerState.Failed)
					backend.SetMute(muted);
			}
		}

		#endregion

		#region IVideoPlayer — frame access

		public long FrameNumber => frameNumber;

		public VideoFrameInfo CurrentFrame
		{
			get
			{
				if (frameNumber == 0 || VideoWidth <= 0 || VideoHeight <= 0)
					return default;

				return new VideoFrameInfo(
					VideoWidth,
					VideoHeight,
					VideoWidth * 4, // RGBA32 stride
					frameNumber,
					EVideoPixelFormat.RGBA32);
			}
		}

		public bool TryCopyCurrentFrame(Span<byte> destination)
		{
			if (!HasMediaLoaded())
				return false;

			if (!backend.TryLockLatestFrame(out VideoFrameHandle handle))
				return false;

			try
			{
				if (destination.Length < handle.ByteCount)
					return false;

				backend.CopyLockedFrame(handle, destination);

				return true;
			}
			finally
			{
				backend.UnlockFrame(handle);
			}
		}

		#endregion

		#region IVideoPlayer — tracks

		public IReadOnlyList<TrackInfo> AudioTracks => audioTracks;

		public IReadOnlyList<TrackInfo> SubtitleTracks => subtitleTracks;

		public int SelectedAudioTrackIndex
		{
			get => selectedAudioTrackIndex;
			set
			{
				if (!HasMediaLoaded())
					return;

				if (audioTracks.Count == 0)
					return;

				int clamped = value < -1 ? -1 : (value >= audioTracks.Count ? audioTracks.Count - 1 : value);

				if (clamped == selectedAudioTrackIndex)
					return;

				selectedAudioTrackIndex = clamped;

				int backendId = clamped < 0 ? -1 : audioTracks[clamped].BackendId;

				backend.SetAudioTrack(backendId);
			}
		}

		public int SelectedSubtitleTrackIndex
		{
			get => selectedSubtitleTrackIndex;
			set
			{
				if (!HasMediaLoaded())
					return;

				int clamped = value < -1 ? -1 : (subtitleTracks.Count == 0
					? -1
					: (value >= subtitleTracks.Count ? subtitleTracks.Count - 1 : value));

				if (clamped == selectedSubtitleTrackIndex)
					return;

				selectedSubtitleTrackIndex = clamped;

				int backendId = clamped < 0 ? -1 : subtitleTracks[clamped].BackendId;

				backend.SetSubtitleTrack(backendId);
			}
		}

		#endregion

		#region IVideoPlayer — stats

		public IVideoPlayerStats Stats => stats;

		#endregion

		#region IVideoPlayer — lifecycle

		public ValueTask InitializeAsync(CancellationToken ct = default)
		{
			ThrowIfDisposed();

			if (state != EVideoPlayerState.Uninitialized)
				return default; // documented no-op (matrix: ·)

			backend.Initialize();

			TransitionTo(EVideoPlayerState.Idle);

			return default;
		}

		public async ValueTask LoadAsync(VideoSource source, CancellationToken ct = default)
		{
			ThrowIfDisposed();

			// Matrix: LoadAsync allowed from Idle, Ready, Opening, Playing,
			// Paused, Buffering, Failed. From Uninitialized it auto-initializes
			// first (documented auto-initialize ergonomics; InitializeAsync is
			// idempotent). Forbidden from Loading / Disposed.
			if (state == EVideoPlayerState.Uninitialized)
				await InitializeAsync(ct);

			if (state == EVideoPlayerState.Loading)
				throw new InvalidOperationException("A load is already in flight");

			// Cancel any prior in-flight load (matrix footnote *).
			CancelPendingLoad();

			// Close prior media (matrix footnote †): volume/looping persist,
			// position resets.
			if (HasMediaLoaded())
			{
				backend.Close();

				ResetMediaState();
			}

			TransitionTo(EVideoPlayerState.Loading);

			loadCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

			loadCompletion = new TaskCompletionSource<bool>(
				TaskCreationOptions.RunContinuationsAsynchronously);

			CancellationToken token = loadCts.Token;

			try
			{
				token.ThrowIfCancellationRequested();

				backend.Open(source);

				// Await the backend's parse notification. The completion is
				// delivered DIRECTLY to the TCS (thread-safe,
				// RunContinuationsAsynchronously) — never through the
				// owner-thread marshaller. If it were marshalled, an owner thread
				// blocked awaiting this very task could never drain the marshaller
				// (deadlock — and in Unity's EditMode runner the main-thread
				// SynchronizationContext froze the suite on exactly this path).
				using (token.Register(
					() => loadCompletion.TrySetCanceled(token)))
				{
					await loadCompletion.Task.ConfigureAwait(false);
				}

				token.ThrowIfCancellationRequested();

				currentSource = source;

				long lengthMs = backend.GetLength();

				duration = lengthMs > 0
					? TimeSpan.FromMilliseconds(lengthMs)
					: TimeSpan.Zero;

				VideoWidth = backend.VideoWidth;

				VideoHeight = backend.VideoHeight;

				UpdateBufferStats();

				RefreshTracks();

				ApplyPersistentSettings();

				reconnectAttempts = 0;

				TransitionTo(EVideoPlayerState.Ready);
			}
			catch (OperationCanceledException)
			{
				// Matrix footnote ‡: the cancelled call completes with
				// OperationCanceledException before the state transition.
				backend.Close();

				TransitionTo(EVideoPlayerState.Idle);

				throw;
			}
			catch (Exception ex)
			{
				TransitionTo(EVideoPlayerState.Failed);

				RaiseError(ex.Message, isFatal: true, exception: ex);

				throw new VideoLoadException($"Failed to load '{source}'", ex);
			}
			finally
			{
				loadCts?.Dispose();
				loadCts = null;
				loadCompletion = null;
			}

			// The Loaded event fires AFTER the try/catch: an exception thrown by a
			// consumer's Loaded handler (e.g. a texture-source recreation) must NOT
			// be misreported as a load failure — the load already succeeded.
			if (state == EVideoPlayerState.Ready)
			{
				Loaded?.Invoke(
					this,
					new VideoLoadedEventArgs(
						source,
						duration,
						VideoWidth,
						VideoHeight));
			}
		}

		public ValueTask ResetAsync(CancellationToken ct = default)
		{
			ThrowIfDisposed();

			if (state == EVideoPlayerState.Uninitialized
				|| state == EVideoPlayerState.Idle)
				return default; // documented no-op

			CancelPendingLoad();

			backend.Close();

			ResetMediaState();

			TransitionTo(EVideoPlayerState.Idle);

			return default;
		}

		#endregion

		#region IVideoPlayer — transport

		public void Play()
		{
			ThrowIfDisposed();

			switch (state)
			{
				case EVideoPlayerState.Ready:
					backend.SetRate(playbackRate);
					backend.Play();
					TransitionTo(EVideoPlayerState.Opening);
					break;

				case EVideoPlayerState.Paused:
					backend.Play();
					TransitionTo(EVideoPlayerState.Playing);
					break;

				case EVideoPlayerState.Opening:
				case EVideoPlayerState.Playing:
				case EVideoPlayerState.Buffering:
					break; // documented no-op

				default:
					throw new InvalidOperationException($"Play() is not valid in state {state}");
			}
		}

		public void Pause()
		{
			ThrowIfDisposed();

			switch (state)
			{
				case EVideoPlayerState.Playing:
				case EVideoPlayerState.Buffering:
					backend.Pause();
					TransitionTo(EVideoPlayerState.Paused);
					break;

				case EVideoPlayerState.Paused:
				case EVideoPlayerState.Ready:
					break; // documented no-op

				default:
					throw new InvalidOperationException($"Pause() is not valid in state {state}");
			}
		}

		public void Stop()
		{
			ThrowIfDisposed();

			switch (state)
			{
				case EVideoPlayerState.Opening:
				case EVideoPlayerState.Playing:
				case EVideoPlayerState.Paused:
				case EVideoPlayerState.Buffering:
					backend.Stop();
					TransitionTo(EVideoPlayerState.Ready);
					break;

				case EVideoPlayerState.Ready:
					break; // documented no-op

				default:
					throw new InvalidOperationException($"Stop() is not valid in state {state}");
			}
		}

		public void Seek(TimeSpan position)
		{
			ThrowIfDisposed();

			if (state < EVideoPlayerState.Ready
				|| state > EVideoPlayerState.Buffering)
				throw new InvalidOperationException($"Seek() is not valid in state {state}");

			if (!IsSeekable)
				return;

			TimeSpan clamped = position < TimeSpan.Zero
				? TimeSpan.Zero
				: (position > duration ? duration : position);

			backend.SetTime((long)clamped.TotalMilliseconds);
		}

		public float PlaybackRate
		{
			get => playbackRate;
			set
			{
				playbackRate = value < 0.25f ? 0.25f : (value > 4f ? 4f : value);

				if (HasMediaLoaded())
					backend.SetRate(playbackRate);
			}
		}

		#endregion

		#region IVideoPlayer — pump

		public void Pump()
		{
			if (disposed)
				return;

			try
			{
				marshaller.Drain();
			}
			catch (Exception ex)
			{
				RaiseError(ex.Message, isFatal: false, exception: ex);
			}

			// Play-time accounting.
			if (state == EVideoPlayerState.Playing || state == EVideoPlayerState.Buffering)
			{
				DateTime now = DateTime.UtcNow;

				if (lastPlayTickUtc != DateTime.MinValue)
					stats.AddPlayTime(now - lastPlayTickUtc);

				lastPlayTickUtc = now;
			}
			else
			{
				lastPlayTickUtc = DateTime.MinValue;
			}

			// Reconnect backoff: wait for the delay, then re-open (pump-driven).
			if (reconnectAttempts > 0
				&& !reconnectInFlight
				&& state == EVideoPlayerState.Failed
				&& currentSource.HasValue
				&& DateTime.UtcNow >= reconnectNotBefore)
			{
				AttemptReconnect();
			}

			// Poll-based loop fallback (off by default).
			if (configuration.PollBasedLoopFallback
				&& isLooping
				&& state == EVideoPlayerState.Playing
				&& duration > TimeSpan.Zero)
			{
				TimeSpan position = Position;

				if (position >= duration - TimeSpan.FromMilliseconds(configuration.LoopEndToleranceMs))
				{
					configuration.LogSink?.Invoke(
						"[VideoPlayer] Poll-based loop fallback engaged (no EndReached from backend)");

					HandleEndReached();
				}
			}
		}

		#endregion

		#region IAsyncDisposable

		public async ValueTask DisposeAsync()
		{
			if (disposed)
				return;

			disposed = true; // callbacks arriving afterwards no-op (threading rule 5)

			CancelPendingLoad();

			try
			{
				if (state >= EVideoPlayerState.Idle && state < EVideoPlayerState.Disposed)
					backend.Close();
			}
			catch
			{
				// Disposal must not throw.
			}

			marshaller.Clear();

			UnsubscribeBackend();

			backend.Dispose();

			TransitionTo(EVideoPlayerState.Disposed);

			await Task.CompletedTask.ConfigureAwait(false);
		}

		#endregion

		#region Backend event plumbing (all marshalled to the owner thread)

		private void SubscribeBackend()
		{
			backend.BackendMediaParsed += OnBackendMediaParsed;
			backend.BackendEndReached += OnBackendEndReached;
			backend.BackendError += OnBackendError;
			backend.BackendVideoTrackChanged += OnBackendVideoTrackChanged;
			backend.BackendBuffering += OnBackendBuffering;
			backend.BackendFrameReady += OnBackendFrameReady;
			backend.BackendPlaying += OnBackendPlaying;
			backend.BackendPaused += OnBackendPaused;
			backend.BackendStopped += OnBackendStopped;
			backend.BackendTrackListChanged += OnBackendTrackListChanged;
		}

		private void UnsubscribeBackend()
		{
			backend.BackendMediaParsed -= OnBackendMediaParsed;
			backend.BackendEndReached -= OnBackendEndReached;
			backend.BackendError -= OnBackendError;
			backend.BackendVideoTrackChanged -= OnBackendVideoTrackChanged;
			backend.BackendBuffering -= OnBackendBuffering;
			backend.BackendFrameReady -= OnBackendFrameReady;
			backend.BackendPlaying -= OnBackendPlaying;
			backend.BackendPaused -= OnBackendPaused;
			backend.BackendStopped -= OnBackendStopped;
			backend.BackendTrackListChanged -= OnBackendTrackListChanged;
		}

		private void OnBackendMediaParsed(object sender, EventArgs e)
		{
			if (disposed)
				return;

			// Reconnect completion is owner-thread (it touches state, raises
			// Loaded, and calls Play) — marshal it via the pump.
			if (reconnectInFlight)
			{
				marshaller.Post(ReconnectLoadCompleted);

				return;
			}

			// Load handshake: complete the TCS DIRECTLY (threadpool-safe). Must
			// NOT be marshalled to the owner thread — if the owner thread is the
			// one awaiting LoadAsync (Unity EditMode test on the main thread),
			// marshalling would deadlock the load.
			loadCompletion?.TrySetResult(true);
		}

		private void OnBackendEndReached(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				// Stale event guard: only Playing honors end-of-media.
				if (state != EVideoPlayerState.Playing && state != EVideoPlayerState.Buffering)
					return;

				HandleEndReached();
			});
		}

		private void OnBackendError(object sender, BackendErrorEventArgs e)
		{
			if (disposed)
				return;

			// A load fault during Loading completes the load task DIRECTLY
			// (threadpool-safe TCS) — never via the owner-thread marshaller, for
			// the same deadlock reason as the parse-completion path. The state
			// transition to Failed + the Loaded/StateChanged events are raised by
			// LoadAsync's own continuation after the fault is observed.
			if (!reconnectInFlight && state == EVideoPlayerState.Loading)
			{
				loadCompletion?.TrySetException(new VideoLoadException(e.Message));

				return;
			}

			marshaller.Post(() =>
			{
				// A reconnect that fails while re-opening is a fresh fatal error.
				if (reconnectInFlight)
				{
					reconnectInFlight = false;

					// Fall through to the normal fatal handling below (which may
					// schedule the next attempt if the cap is not yet reached).
				}

				if (e.IsFatal)
				{
					bool willReconnect = configuration.ReconnectOnStreamLoss
						&& currentSource.HasValue
						&& currentSource.Value.IsNetwork
						&& reconnectAttempts < configuration.ReconnectMaxAttempts
						&& (state == EVideoPlayerState.Playing
							|| state == EVideoPlayerState.Buffering
							|| state == EVideoPlayerState.Opening
							|| state == EVideoPlayerState.Loading);

					if (willReconnect)
					{
						reconnectAttempts++;

						TimeSpan reconnectDelay = TimeSpan.FromMilliseconds(
							250.0 * Math.Pow(2.0, reconnectAttempts - 1));

						if (reconnectDelay > TimeSpan.FromSeconds(8))
							reconnectDelay = TimeSpan.FromSeconds(8);

						reconnectNotBefore = DateTime.UtcNow + reconnectDelay;

						TransitionTo(EVideoPlayerState.Failed);

						RaiseError(
							$"Stream lost; reconnect attempt {reconnectAttempts}/{configuration.ReconnectMaxAttempts} in {reconnectDelay.TotalSeconds:F1}s",
							isFatal: false);

						return;
					}

					reconnectAttempts = 0;

					TransitionTo(EVideoPlayerState.Failed);

					RaiseError(e.Message, isFatal: true);

					return;
				}

				RaiseError(e.Message, isFatal: false);
			});
		}

		private void OnBackendVideoTrackChanged(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				int newWidth = backend.VideoWidth;
				int newHeight = backend.VideoHeight;

				if (newWidth <= 0 || newHeight <= 0)
					return;

				if (newWidth == VideoWidth && newHeight == VideoHeight)
					return;

				VideoWidth = newWidth;
				VideoHeight = newHeight;

				UpdateBufferStats();

				VideoTrackChanged?.Invoke(
					this,
					new VideoTrackChangedEventArgs(newWidth, newHeight));
			});
		}

		private void OnBackendBuffering(object sender, float progress)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				if (state == EVideoPlayerState.Playing && progress < 1f)
					TransitionTo(EVideoPlayerState.Buffering);
				else if (state == EVideoPlayerState.Buffering && progress >= 1f)
					TransitionTo(EVideoPlayerState.Playing);

				Buffering?.Invoke(this, new BufferingEventArgs(progress));
			});
		}

		private void OnBackendFrameReady(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				if (state != EVideoPlayerState.Playing
					&& state != EVideoPlayerState.Buffering
					&& state != EVideoPlayerState.Paused
					&& state != EVideoPlayerState.Opening)
					return;

				frameNumber++;

				stats.RecordFramePresented();

				frameRateMeter.Record(DateTime.UtcNow);

				bool restarted = loopRestartPending;

				loopRestartPending = false;

				FramePresented?.Invoke(
					this,
					new FramePresentedEventArgs(frameNumber, restarted));
			});
		}

		private void OnBackendPlaying(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				if (state == EVideoPlayerState.Opening || state == EVideoPlayerState.Buffering)
					TransitionTo(EVideoPlayerState.Playing);
			});
		}

		private void OnBackendPaused(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				if (state == EVideoPlayerState.Playing || state == EVideoPlayerState.Buffering)
					TransitionTo(EVideoPlayerState.Paused);
			});
		}

		private void OnBackendStopped(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				// During a loop restart VLC emits Stopped for the finished pass
				// before (and sometimes just after) the restarted Playing — those
				// Stopped events are stale. Guard by a short wall-clock window
				// rather than the loopRestartPending flag alone: the flag clears on
				// the first presented frame, but VLC's trailing Stopped can land
				// after it on real hardware.
				if (isLooping
					&& DateTime.UtcNow - lastLoopRestartUtc < LoopRestartStaleWindow)
					return;

				if (state == EVideoPlayerState.Playing
					|| state == EVideoPlayerState.Paused
					|| state == EVideoPlayerState.Buffering
					|| state == EVideoPlayerState.Opening)
					TransitionTo(EVideoPlayerState.Ready);
			});
		}

		private void OnBackendTrackListChanged(object sender, EventArgs e)
		{
			if (disposed)
				return;

			marshaller.Post(() =>
			{
				RefreshTracks();

				TrackListChanged?.Invoke(this, EventArgs.Empty);
			});
		}

		#endregion

		#region Internals

		private void HandleEndReached()
		{
			EndReached?.Invoke(this, EventArgs.Empty);

			if (isLooping)
			{
				// Single restart path, owner thread, no state churn.
				backend.SetTime(0);

				backend.SetRate(playbackRate);

				backend.Play();

				loopRestartPending = true;

				lastLoopRestartUtc = DateTime.UtcNow;
			}
			else
			{
				TransitionTo(EVideoPlayerState.Ready);
			}
		}

		private void AttemptReconnect()
		{
			if (!currentSource.HasValue)
			{
				reconnectAttempts = 0;

				return;
			}

			VideoSource source = currentSource.Value;

			reconnectInFlight = true; // pump-driven: no re-entry until parsed/error

			configuration.LogSink?.Invoke(
				$"[VideoPlayer] Reconnecting to {source} (attempt {reconnectAttempts}/{configuration.ReconnectMaxAttempts})");

			backend.Close();

			ResetMediaState(keepSource: true);

			TransitionTo(EVideoPlayerState.Loading);

			// Reconnect reuses the open machinery without surfacing as a fresh
			// LoadAsync call; the BackendMediaParsed handler completes it on a
			// later pump (ReconnectLoadCompleted).
			backend.Open(source);
		}

		/// <summary>
		/// Completes a pump-driven reconnect: media parsed, so restore playback
		/// state and resume. Called from the BackendMediaParsed handler when
		/// <see cref="reconnectInFlight"/> is set.
		/// </summary>
		private void ReconnectLoadCompleted()
		{
			reconnectInFlight = false;

			if (!currentSource.HasValue)
				return;

			long lengthMs = backend.GetLength();

			duration = lengthMs > 0
				? TimeSpan.FromMilliseconds(lengthMs)
				: TimeSpan.Zero;

			VideoWidth = backend.VideoWidth;

			VideoHeight = backend.VideoHeight;

			UpdateBufferStats();

			RefreshTracks();

			ApplyPersistentSettings();

			reconnectAttempts = 0;

			TransitionTo(EVideoPlayerState.Ready);

			Loaded?.Invoke(
				this,
				new VideoLoadedEventArgs(currentSource.Value, duration, VideoWidth, VideoHeight));

			// Resume playback after a successful reconnect.
			Play();
		}

		private void RefreshTracks()
		{
			audioTracks = backend.GetAudioTracks() ?? (IReadOnlyList<TrackInfo>)Array.Empty<TrackInfo>();

			subtitleTracks = backend.GetSubtitleTracks() ?? (IReadOnlyList<TrackInfo>)Array.Empty<TrackInfo>();

			selectedAudioTrackIndex = audioTracks.Count > 0 ? 0 : -1;

			selectedSubtitleTrackIndex = -1; // subtitles off by default
		}

		private void ApplyPersistentSettings()
		{
			// Volume, mute, looping and rate are player-level settings that
			// survive loads (MIGRATION behavioral change 6).
			backend.SetVolume((int)(volume * 100f));

			backend.SetMute(muted);

			backend.SetRate(playbackRate);
		}

		private void UpdateBufferStats()
		{
			// Informational: the backend owns the actual ring; occupancy is
			// computed from the agreed dimensions + configured ring size.
			if (VideoWidth <= 0 || VideoHeight <= 0)
			{
				stats.SetBufferBytes(0);

				return;
			}

			stats.SetBufferBytes(
				(long)VideoWidth * VideoHeight * 4 * configuration.MaxFrameBuffers);
		}

		private void ResetMediaState(bool keepSource = false)
		{
			if (!keepSource)
				currentSource = null;

			duration = TimeSpan.Zero;

			VideoWidth = 0;
			VideoHeight = 0;

			frameNumber = 0;

			loopRestartPending = false;

			audioTracks = Array.Empty<TrackInfo>();

			subtitleTracks = Array.Empty<TrackInfo>();

			selectedAudioTrackIndex = -1;

			selectedSubtitleTrackIndex = -1;

			stats.ResetSession();

			stats.SetBufferBytes(0);
		}

		private void CancelPendingLoad()
		{
			if (loadCts != null)
			{
				try
				{
					loadCts.Cancel();
				}
				catch (ObjectDisposedException)
				{
					// Already torn down.
				}
			}
		}

		private bool HasMediaLoaded()
		{
			return state >= EVideoPlayerState.Ready
				&& state <= EVideoPlayerState.Buffering;
		}

		private void TransitionTo(EVideoPlayerState newState)
		{
			if (state == newState)
				return;

			EVideoPlayerState previous = state;

			state = newState;

			StateChanged?.Invoke(
				this,
				new VideoPlayerStateChangedEventArgs(previous, newState));
		}

		private void RaiseError(string message, bool isFatal, Exception exception = null)
		{
			ErrorOccurred?.Invoke(
				this,
				new VideoPlayerErrorEventArgs(message, isFatal, exception));
		}

		private void ThrowIfDisposed()
		{
			if (disposed || state == EVideoPlayerState.Disposed)
				throw new ObjectDisposedException(nameof(VideoPlayer));
		}

		private static float Clamp01(float value)
		{
			return value < 0f ? 0f : (value > 1f ? 1f : value);
		}

		#endregion

		#region Events

		public event EventHandler<VideoPlayerStateChangedEventArgs> StateChanged;

		public event EventHandler<VideoLoadedEventArgs> Loaded;

		public event EventHandler EndReached;

		public event EventHandler<VideoPlayerErrorEventArgs> ErrorOccurred;

		public event EventHandler<VideoTrackChangedEventArgs> VideoTrackChanged;

		public event EventHandler<BufferingEventArgs> Buffering;

		public event EventHandler<FramePresentedEventArgs> FramePresented;

		public event EventHandler TrackListChanged;

		#endregion
	}
}
