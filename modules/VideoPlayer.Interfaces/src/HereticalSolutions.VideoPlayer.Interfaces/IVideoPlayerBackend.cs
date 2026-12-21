using System;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// The decode-backend seam. Implemented by the LibVLC backend and — in
	/// the future — by platform-native bridges (AVFoundation/ExoPlayer) for
	/// iOS/Android.
	///
	/// The backend is a thin, <b>state-unaware</b> wrapper: the core
	/// <c>VideoPlayer</c> owns the state machine and all policy. Backends are
	/// entered only from the player owner thread, except where the underlying
	/// engine requires callback-context replies (frame lock/unlock). All
	/// backend-originated events may be raised on backend threads; the core
	/// marshals them before acting.
	///
	/// Not intended for consumer use.
	/// </summary>
	public interface IVideoPlayerBackend
		: IDisposable
	{
		#region Lifecycle

		void Initialize();

		/// <summary>
		/// Opens a source. Asynchronous internally; progress surfaces through
		/// <see cref="BackendMediaParsed"/> / <see cref="BackendVideoTrackChanged"/>.
		/// </summary>
		void Open(VideoSource source);

		void Close();

		#endregion

		#region Transport

		void Play();

		void Pause();

		void Stop();

		void SetTime(long milliseconds);

		long GetTime();

		long GetLength();

		/// <summary>Playback rate 0.25..4.0; 1.0 = normal.</summary>
		void SetRate(float rate);

		#endregion

		#region Audio

		/// <summary>Volume 0..100.</summary>
		void SetVolume(int percent);

		void SetMute(bool muted);

		#endregion

		#region Video format + frame pump

		int VideoWidth { get; }

		int VideoHeight { get; }

		/// <summary>
		/// Locks the newest complete frame for reading. Returns false when no
		/// frame has been decoded yet. The handle is implementation-defined.
		/// </summary>
		bool TryLockLatestFrame(out VideoFrameHandle handle);

		/// <summary>
		/// Copies the locked frame's pixels into <paramref name="destination"/>.
		/// The span must be at least <see cref="VideoFrameHandle.ByteCount"/> long.
		/// Only valid between <see cref="TryLockLatestFrame"/> and <see cref="UnlockFrame"/>.
		/// </summary>
		void CopyLockedFrame(VideoFrameHandle handle, Span<byte> destination);

		void UnlockFrame(VideoFrameHandle handle);

		#endregion

		#region Track selection

		IReadOnlyList<TrackInfo> GetAudioTracks();

		IReadOnlyList<TrackInfo> GetSubtitleTracks();

		/// <summary>Selects by <see cref="TrackInfo.BackendId"/>; -1 = backend default.</summary>
		void SetAudioTrack(int backendId);

		/// <summary>Selects by <see cref="TrackInfo.BackendId"/>; -1 disables subtitles.</summary>
		void SetSubtitleTrack(int backendId);

		#endregion

		#region Notifications (backend threads; core marshals)

		/// <summary>Media opened and parsed; dimensions/duration available.</summary>
		event EventHandler BackendMediaParsed;

		event EventHandler BackendEndReached;

		event EventHandler<BackendErrorEventArgs> BackendError;

		event EventHandler BackendVideoTrackChanged;

		/// <summary>Buffer fill progress 0..1 (network streams).</summary>
		event EventHandler<float> BackendBuffering;

		event EventHandler BackendFrameReady;

		event EventHandler BackendPlaying;

		event EventHandler BackendPaused;

		event EventHandler BackendStopped;

		/// <summary>Audio/subtitle track lists changed (mid-stream).</summary>
		event EventHandler BackendTrackListChanged;

		#endregion
	}
}
