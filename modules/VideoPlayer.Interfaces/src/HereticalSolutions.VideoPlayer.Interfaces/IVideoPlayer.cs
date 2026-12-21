using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// The main video player interface. UI-agnostic and engine-agnostic:
	/// usable headlessly, inside Unity, or on a non-Unity host.
	///
	/// Lifecycle is asynchronous where the work is asynchronous:
	/// <see cref="InitializeAsync"/> / <see cref="LoadAsync"/> /
	/// <see cref="ResetAsync"/> /
	/// <see cref="System.IAsyncDisposable.DisposeAsync"/> are awaited;
	/// cancellation is threaded through every operation. Transport commands
	/// (Play/Pause/Stop/Seek) are synchronous; their effects surface via
	/// state changes and events.
	///
	/// Threading contract: all members are owner-thread-affined (the thread
	/// that called <see cref="InitializeAsync"/>). Backend callbacks are
	/// marshalled by the implementation before any event is raised, so events
	/// never fire concurrently with each other.
	///
	/// The normative state transition matrix is documented in
	/// plans/video_player_v2_ARCHITECTURE.md §3.
	/// </summary>
	public interface IVideoPlayer
		: IAsyncDisposable
	{
		#region State

		/// <summary>The current lifecycle state.</summary>
		EVideoPlayerState State { get; }

		/// <summary>State == Playing.</summary>
		bool IsPlaying { get; }

		/// <summary>State == Paused (the backend's real paused state).</summary>
		bool IsPaused { get; }

		#endregion

		#region Media

		/// <summary>The loaded file path or URL; null when none.</summary>
		string CurrentSource { get; }

		/// <summary>Total duration; <see cref="TimeSpan.Zero"/> when unknown (streams).</summary>
		TimeSpan Duration { get; }

		/// <summary>Playback position; zero when no media.</summary>
		TimeSpan Position { get; }

		bool IsSeekable { get; }

		/// <summary>May be set in any state from Ready onward.</summary>
		bool IsLooping { get; set; }

		#endregion

		#region Video info (valid from Ready onward; zero/default before)

		int VideoWidth { get; }

		int VideoHeight { get; }

		/// <summary>width/height; 16:9 when unknown.</summary>
		float AspectRatio { get; }

		/// <summary>
		/// Measured from presented frames; falls back to the container rate;
		/// 0 when neither is known.
		/// </summary>
		float FrameRate { get; }

		#endregion

		#region Audio

		/// <summary>0..1, clamped; persists across loads.</summary>
		float Volume { get; set; }

		bool Muted { get; set; }

		#endregion

		#region Frame access (engine-free)

		/// <summary>Monotonically increasing; +1 per presented frame.</summary>
		long FrameNumber { get; }

		/// <summary>Layout metadata of the latest presented frame.</summary>
		VideoFrameInfo CurrentFrame { get; }

		/// <summary>
		/// Copies the latest presented frame into <paramref name="destination"/>.
		/// Returns false when no frame is available or the span is too small.
		/// </summary>
		bool TryCopyCurrentFrame(Span<byte> destination);

		#endregion

		#region Track selection

		/// <summary>Empty when none/unknown.</summary>
		IReadOnlyList<TrackInfo> AudioTracks { get; }

		/// <summary>Empty when none/unknown.</summary>
		IReadOnlyList<TrackInfo> SubtitleTracks { get; }

		/// <summary>Index into <see cref="AudioTracks"/>; -1 = backend default. No-op without media.</summary>
		int SelectedAudioTrackIndex { get; set; }

		/// <summary>Index into <see cref="SubtitleTracks"/>; -1 = disabled. No-op without media.</summary>
		int SelectedSubtitleTrackIndex { get; set; }

		#endregion

		#region Live telemetry

		IVideoPlayerStats Stats { get; }

		#endregion

		#region Lifecycle (async-honest)

		ValueTask InitializeAsync(CancellationToken ct = default);

		/// <summary>
		/// Loads a source. From <see cref="EVideoPlayerState.Uninitialized"/> it
		/// auto-initializes first.
		/// </summary>
		ValueTask LoadAsync(VideoSource source, CancellationToken ct = default);

		/// <summary>Failed/Ready → Idle; releases the current media.</summary>
		ValueTask ResetAsync(CancellationToken ct = default);

		#endregion

		#region Transport (synchronous commands; effects surface via events)

		/// <summary>From Ready/Paused; <see cref="InvalidOperationException"/> otherwise.</summary>
		void Play();

		/// <summary>From Playing/Buffering; no-op in Paused.</summary>
		void Pause();

		/// <summary>From Playing/Paused/Buffering/Opening → Ready, Position = 0.</summary>
		void Stop();

		/// <summary>Clamped to [0, Duration]; no-op when not seekable.</summary>
		void Seek(TimeSpan position);

		/// <summary>0.25..4.0, clamped; 1.0 = normal; applies live.</summary>
		float PlaybackRate { get; set; }

		#endregion

		#region Per-frame pump

		/// <summary>
		/// Drives the marshaller drain, loop fallback poll, FPS meter, and
		/// reconnect backoff. Called once per frame by whatever owns the player
		/// (Unity adapter, Silk.NET host loop, editor window). The core has no
		/// thread of its own.
		/// </summary>
		void Pump();

		#endregion

		#region Events

		event EventHandler<VideoPlayerStateChangedEventArgs> StateChanged;

		/// <summary>After a successful <see cref="LoadAsync"/>.</summary>
		event EventHandler<VideoLoadedEventArgs> Loaded;

		/// <summary>Before any loop restart.</summary>
		event EventHandler EndReached;

		event EventHandler<VideoPlayerErrorEventArgs> ErrorOccurred;

		/// <summary>Dimensions changed mid-stream.</summary>
		event EventHandler<VideoTrackChangedEventArgs> VideoTrackChanged;

		/// <summary>0..1 buffer fill progress (network streams).</summary>
		event EventHandler<BufferingEventArgs> Buffering;

		/// <summary>Carries the frame number of each presented frame.</summary>
		event EventHandler<FramePresentedEventArgs> FramePresented;

		/// <summary>Audio/subtitle track lists refreshed (load or mid-stream).</summary>
		event EventHandler TrackListChanged;

		#endregion
	}
}
