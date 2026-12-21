using System;
using System.Collections.Generic;

using LibVLCSharp.Shared;

using HereticalSolutions.VideoPlayer.Internal;

namespace HereticalSolutions.VideoPlayer.LibVLC
{
	/// <summary>
	/// LibVLCSharp-backed decode backend. Thin and state-unaware: the core
	/// <see cref="VideoPlayer"/> owns the state machine and all policy.
	///
	/// Threading (ARCHITECTURE §5): all public methods are owner-thread only,
	/// except the VLC video lock/unlock callbacks, which write into a pinned
	/// <see cref="FrameRingBuffer"/>. VLC events are forwarded verbatim as
	/// backend events — the core marshals them; nothing here calls back into
	/// VLC from an event handler.
	/// </summary>
	public sealed class LibVLCVideoPlayerBackend
		: IVideoPlayerBackend
	{
		private const string VideoChroma = "RGBA"; // R,G,B,A memory order — matches Unity TextureFormat.RGBA32.
		                                           // (The legacy backend used "RV32", which is BGRA on little-endian → R/B swap tint.)

		private readonly VideoPlayerConfiguration configuration;

		private readonly IEnumerable<string> candidateLibraryDirs;

		private LibVLCSharp.Shared.LibVLC libVLC;

		private MediaPlayer mediaPlayer;

		private Media currentMedia;

		private FrameRingBuffer frameRing;

		// Rings taken out of service. NOT disposed immediately: VLC's decoder
		// threads may still hold a raw pointer into a retired ring mid-callback
		// (Stop() is asynchronous). Retired rings are disposed only when a new
		// ring is created (the old video output is gone by then) or on backend
		// teardown. Immediate disposal would be a use-after-free native crash.
		private readonly List<FrameRingBuffer> retiredRings = new List<FrameRingBuffer>();

		private int frameWidth;

		private int frameHeight;

		private int pendingWriteIndex = -1;

		private bool disposed;

		// Tracks whether the CURRENT media has reported Playing since the last
		// Open. Used to suppress the stale Stopped event that VLC emits for the
		// PREVIOUS media's async Stop() — without this, a reload-while-playing
		// kills the new playback the moment it opens (the old media's trailing
		// Stopped arrives after the new Open).
		private bool currentMediaStartedPlaying;

		public LibVLCVideoPlayerBackend(
			VideoPlayerConfiguration configuration,
			IEnumerable<string> candidateLibraryDirs = null)
		{
			this.configuration = configuration ?? VideoPlayerConfiguration.Default();

			this.candidateLibraryDirs = candidateLibraryDirs;
		}

		#region IVideoPlayerBackend — lifecycle

		public void Initialize()
		{
			ThrowIfDisposed();

			if (libVLC != null)
				return; // idempotent

			try
			{
				LibVLCSharpBridge.EnsureInitialized(candidateLibraryDirs);
			}
			catch (Exception ex)
			{
				// Missing/native-mismatch: surface the platform-appropriate fix.
				throw new InvalidOperationException(
					LibVLCRuntimeProbe.Diagnose(candidateLibraryDirs),
					ex);
			}

			var options = new List<string>
			{
				"--no-video-title-show",
				"--no-osd",
				$"--network-caching={configuration.NetworkCachingMs}",
			};

			if (!configuration.HardwareDecodingPreferred)
				options.Add("--no-hw-dec");

			libVLC = new LibVLCSharp.Shared.LibVLC(options.ToArray());

			mediaPlayer = new MediaPlayer(libVLC)
			{
				EnableHardwareDecoding = configuration.HardwareDecodingPreferred,
			};

			mediaPlayer.EndReached += OnEndReached;
			mediaPlayer.EncounteredError += OnEncounteredError;
			mediaPlayer.Buffering += OnBuffering;
			mediaPlayer.Playing += OnPlaying;
			mediaPlayer.Paused += OnPaused;
			mediaPlayer.Stopped += OnStopped;
			mediaPlayer.ESAdded += OnESAdded;
		}

		public void Open(VideoSource source)
		{
			ThrowIfDisposed();
			ThrowIfNotInitialized();

			Close();

			currentMedia = source.IsNetwork
				? new Media(libVLC, new Uri(source.Uri))
				: new Media(libVLC, source.Uri, FromType.FromPath);

			currentMedia.ParsedChanged += OnMediaParsedChanged;

			mediaPlayer.Media = currentMedia;

			// New generation: the previous media's trailing Stopped must not be
			// attributed to this media. (The flag is actually reset at the start
			// of Close(), which runs before this; re-asserting here keeps Open()
			// correct even if called on a fresh backend with no prior media.)
			currentMediaStartedPlaying = false;

			// Async parse; completion (or failure) arrives via ParsedChanged.
			// A timeout guards against streams that never finish parsing.
			currentMedia.Parse(MediaParseOptions.ParseNetwork, timeout: 10_000);
		}

		public void Close()
		{
			if (mediaPlayer == null)
				return;

			// Reset the generation flag BEFORE Stop(): the Stopped that Stop()
			// fires (synchronously) belongs to the media being torn down, and must
			// not be forwarded as a state event — otherwise a reload-while-playing
			// forwards a Stopped that later kills the freshly-opened playback.
			// Manual Stop() (user transport) does NOT go through Close(), so its
			// Stopped is still forwarded normally.
			currentMediaStartedPlaying = false;

			try
			{
				if (mediaPlayer.IsPlaying)
					mediaPlayer.Stop();
			}
			catch
			{
				// Stop failures during teardown are non-actionable.
			}

			if (currentMedia != null)
			{
				currentMedia.ParsedChanged -= OnMediaParsedChanged;

				currentMedia.Dispose();

				currentMedia = null;
			}

			// Retire, don't dispose: VLC's decoder threads may still be writing
			// into the ring's pinned buffers (Stop is asynchronous). The retired
			// ring keeps its memory pinned until a new ring replaces it or the
			// backend is disposed — preventing the use-after-free native crash on
			// load-while-playing.
			RetireFrameRing();
		}

		#endregion

		#region IVideoPlayerBackend — transport

		public void Play()
		{
			ThrowIfDisposed();

			mediaPlayer?.Play();
		}

		public void Pause()
		{
			ThrowIfDisposed();

			mediaPlayer?.Pause();
		}

		public void Stop()
		{
			ThrowIfDisposed();

			mediaPlayer?.Stop();
		}

		public void SetTime(long milliseconds)
		{
			ThrowIfDisposed();

			if (mediaPlayer != null)
				mediaPlayer.Time = milliseconds;
		}

		public long GetTime()
		{
			return mediaPlayer?.Time ?? 0;
		}

		public long GetLength()
		{
			// mediaPlayer.Length is -1 until playback starts (VLC behavior);
			// the parsed media duration is available immediately after parse.
			if (currentMedia != null && currentMedia.Duration > 0)
				return currentMedia.Duration;

			long length = mediaPlayer?.Length ?? 0;

			return length > 0 ? length : 0;
		}

		public void SetRate(float rate)
		{
			ThrowIfDisposed();

			mediaPlayer?.SetRate(rate);
		}

		#endregion

		#region IVideoPlayerBackend — audio

		public void SetVolume(int percent)
		{
			ThrowIfDisposed();

			if (mediaPlayer != null)
				mediaPlayer.Volume = percent < 0 ? 0 : (percent > 100 ? 100 : percent);
		}

		public void SetMute(bool muted)
		{
			ThrowIfDisposed();

			if (mediaPlayer != null)
				mediaPlayer.Mute = muted;
		}

		#endregion

		#region IVideoPlayerBackend — video format + frame pump

		public int VideoWidth => frameWidth;

		public int VideoHeight => frameHeight;

		public bool TryLockLatestFrame(out VideoFrameHandle handle)
		{
			handle = default;

			var ring = frameRing;

			if (ring == null)
				return false;

			// The handle carries the ring reference through the token contract:
			// the token is unused for lookup because the core copies via the ring
			// directly (see CopyLockedFrame). We validate there IS a frame by a
			// trial copy of zero length.
			if (!ring.HasLatest)
				return false;

			handle = new VideoFrameHandle(0, ring.Width, ring.Height, ring.StrideBytes);

			return true;
		}

		public void CopyLockedFrame(VideoFrameHandle handle, Span<byte> destination)
		{
			frameRing?.TryCopyLatest(destination);
		}

		public void UnlockFrame(VideoFrameHandle handle)
		{
			// The ring's copy path is internally locked; nothing to release.
		}

		#endregion

		#region IVideoPlayerBackend — tracks

		public IReadOnlyList<TrackInfo> GetAudioTracks()
		{
			return CollectTracks(TrackType.Audio);
		}

		public IReadOnlyList<TrackInfo> GetSubtitleTracks()
		{
			return CollectTracks(TrackType.Text);
		}

		public void SetAudioTrack(int backendId)
		{
			ThrowIfDisposed();

			if (mediaPlayer != null)
				mediaPlayer.SetAudioTrack(backendId);
		}

		public void SetSubtitleTrack(int backendId)
		{
			ThrowIfDisposed();

			if (mediaPlayer != null)
				mediaPlayer.SetSpu(backendId);
		}

		#endregion

		#region VLC event handlers (forwarded verbatim; core marshals)

		private void OnMediaParsedChanged(object sender, MediaParsedChangedEventArgs e)
		{
			if (e.ParsedStatus == MediaParsedStatus.Done)
			{
				ProbeVideoDimensions();

				BackendMediaParsed?.Invoke(this, EventArgs.Empty);
			}
			else
			{
				BackendError?.Invoke(
					this,
					new BackendErrorEventArgs(
						$"Media parse failed ({e.ParsedStatus})",
						isFatal: true));
			}
		}

		private void OnEndReached(object sender, EventArgs e)
		{
			BackendEndReached?.Invoke(this, EventArgs.Empty);
		}

		private void OnEncounteredError(object sender, EventArgs e)
		{
			string message = libVLC?.LastLibVLCError ?? "unknown playback error";

			BackendError?.Invoke(
				this,
				new BackendErrorEventArgs(message, isFatal: true));
		}

		private void OnBuffering(object sender, MediaPlayerBufferingEventArgs e)
		{
			BackendBuffering?.Invoke(this, e.Cache / 100f); // VLC reports 0..100
		}

		private void OnPlaying(object sender, EventArgs e)
		{
			currentMediaStartedPlaying = true;

			BackendPlaying?.Invoke(this, EventArgs.Empty);
		}

		private void OnPaused(object sender, EventArgs e)
		{
			BackendPaused?.Invoke(this, EventArgs.Empty);
		}

		private void OnStopped(object sender, EventArgs e)
		{
			// Suppress the stale Stopped from the previous media's async Stop()
			// (arrives after the new media's Open). Only forward a Stopped for a
			// media that actually started playing in this generation.
			if (!currentMediaStartedPlaying)
				return;

			BackendStopped?.Invoke(this, EventArgs.Empty);
		}

		private void OnESAdded(object sender, MediaPlayerESAddedEventArgs e)
		{
			if (e.Type == TrackType.Video)
			{
				// A new video elementary stream may carry new dimensions.
				ProbeVideoDimensions();

				BackendVideoTrackChanged?.Invoke(this, EventArgs.Empty);
			}
			else if (e.Type == TrackType.Audio || e.Type == TrackType.Text)
			{
				BackendTrackListChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		#endregion

		#region Video callback wiring (VLC decode threads)

		private void ProbeVideoDimensions()
		{
			if (currentMedia == null)
				return;

			foreach (var track in currentMedia.Tracks)
			{
				if (track.TrackType != TrackType.Video)
					continue;

				uint w = track.Data.Video.Width;
				uint h = track.Data.Video.Height;

				if (w == 0 || h == 0)
					return;

				SetupVideoPipeline((int)w, (int)h);

				return;
			}
		}

		private void SetupVideoPipeline(int width, int height)
		{
			if (width == frameWidth && height == frameHeight && frameRing != null)
				return;

			// A new ring means a new video output is starting — the previous
			// output's decoder threads are gone, so it's now safe to actually
			// dispose any retired rings.
			DisposeRetiredRings();

			// Retire the current ring (keeps its pinned memory alive in case a
			// trailing callback still references it).
			RetireFrameRing();

			frameWidth = width;
			frameHeight = height;

			frameRing = new FrameRingBuffer(
				configuration.MaxFrameBuffers,
				width,
				height);

			mediaPlayer.SetVideoFormat(
				VideoChroma,
				(uint)width,
				(uint)height,
				(uint)(width * 4));

			mediaPlayer.SetVideoCallbacks(
				VideoLockCallback,
				VideoUnlockCallback,
				VideoDisplayCallback);
		}

		private IntPtr VideoLockCallback(IntPtr opaque, IntPtr planes)
		{
			// VLC decode thread context: no allocation, no LINQ, no logging.
			var ring = frameRing;

			if (ring == null)
				return IntPtr.Zero;

			pendingWriteIndex = ring.AcquireWriteBuffer();

			System.Runtime.InteropServices.Marshal.WriteIntPtr(
				planes,
				ring.GetBufferPointer(pendingWriteIndex));

			return IntPtr.Zero;
		}

		private void VideoUnlockCallback(IntPtr opaque, IntPtr picture, IntPtr planes)
		{
			var ring = frameRing;

			if (ring == null || pendingWriteIndex < 0)
				return;

			ring.Publish(pendingWriteIndex);

			pendingWriteIndex = -1;

			BackendFrameReady?.Invoke(this, EventArgs.Empty);
		}

		private void VideoDisplayCallback(IntPtr opaque, IntPtr picture)
		{
			// Presentation marker only; frames are read from the ring.
		}

		#endregion

		#region Helpers

		private IReadOnlyList<TrackInfo> CollectTracks(TrackType type)
		{
			if (currentMedia == null)
				return Array.Empty<TrackInfo>();

			var result = new List<TrackInfo>();

			foreach (var track in currentMedia.Tracks)
			{
				if (track.TrackType != type)
					continue;

				string label = string.IsNullOrEmpty(track.Description)
					? $"Track {track.Id}"
					: track.Description;

				result.Add(new TrackInfo(track.Id, track.Language, label));
			}

			return result;
		}

		/// <summary>
		/// Takes the current ring out of service without disposing it. The ring's
		/// pinned memory stays valid (VLC decoder threads may still reference it
		/// mid-callback after Stop); it's disposed later by
		/// <see cref="DisposeRetiredRings"/> once a new output has started.
		/// </summary>
		private void RetireFrameRing()
		{
			if (frameRing == null)
				return;

			frameRing.ClearFilled();

			retiredRings.Add(frameRing);

			frameRing = null;

			frameWidth = 0;

			frameHeight = 0;

			pendingWriteIndex = -1;
		}

		/// <summary>
		/// Disposes retired rings. Only call when a new video output is starting
		/// (old decoder threads gone) or on backend teardown.
		/// </summary>
		private void DisposeRetiredRings()
		{
			foreach (var ring in retiredRings)
				ring.Dispose();

			retiredRings.Clear();
		}

		private void ThrowIfDisposed()
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(LibVLCVideoPlayerBackend));
		}

		private void ThrowIfNotInitialized()
		{
			if (libVLC == null)
				throw new InvalidOperationException("Backend not initialized");
		}

		#endregion

		#region IDisposable

		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			if (mediaPlayer != null)
			{
				mediaPlayer.EndReached -= OnEndReached;
				mediaPlayer.EncounteredError -= OnEncounteredError;
				mediaPlayer.Buffering -= OnBuffering;
				mediaPlayer.Playing -= OnPlaying;
				mediaPlayer.Paused -= OnPaused;
				mediaPlayer.Stopped -= OnStopped;
				mediaPlayer.ESAdded -= OnESAdded;
			}

			Close();

			// Teardown: safe to dispose everything now (no new output will start).
			DisposeRetiredRings();

			frameRing?.Dispose();

			frameRing = null;

			mediaPlayer?.Dispose();

			mediaPlayer = null;

			libVLC?.Dispose();

			libVLC = null;
		}

		#endregion

		#region Backend events

		public event EventHandler BackendMediaParsed;

		public event EventHandler BackendEndReached;

		public event EventHandler<BackendErrorEventArgs> BackendError;

		public event EventHandler BackendVideoTrackChanged;

		public event EventHandler<float> BackendBuffering;

		public event EventHandler BackendFrameReady;

		public event EventHandler BackendPlaying;

		public event EventHandler BackendPaused;

		public event EventHandler BackendStopped;

		public event EventHandler BackendTrackListChanged;

		#endregion
	}
}
