using System;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer.Internal
{
	/// <summary>
	/// Scripted in-memory backend for tests: no native dependencies, no real
	/// decoding. Test code drives it by setting <see cref="CurrentTimeMs"/> and
	/// raising events via the <c>Raise*</c> methods; all transport calls are
	/// recorded in <see cref="CallLog"/> for assertions.
	/// </summary>
	public sealed class MockVideoPlayerBackend
		: IVideoPlayerBackend
	{
		public MockVideoPlayerBackend(
			int videoWidth = 640,
			int videoHeight = 360,
			long lengthMs = 10_000)
		{
			VideoWidth = videoWidth;
			VideoHeight = videoHeight;
			LengthMs = lengthMs;

			AudioTrackList = new List<TrackInfo>
			{
				new TrackInfo(0, "en", "English"),
				new TrackInfo(1, "de", "German"),
			};

			SubtitleTrackList = new List<TrackInfo>
			{
				new TrackInfo(0, "en", "English subtitles"),
				new TrackInfo(1, "de", "German subtitles"),
			};
		}

		#region Scripted state

		public int VideoWidth { get; set; }

		public int VideoHeight { get; set; }

		public long LengthMs { get; set; }

		public long CurrentTimeMs { get; set; }

		public int VolumePercent { get; private set; } = 100;

		public bool IsMuted { get; private set; }

		public float Rate { get; private set; } = 1f;

		public int LastAudioTrackId { get; private set; } = -1;

		public int LastSubtitleTrackId { get; private set; } = -2;

		public List<TrackInfo> AudioTrackList { get; set; }

		public List<TrackInfo> SubtitleTrackList { get; set; }

		/// <summary>Recorded transport/lifecycle calls, in order.</summary>
		public readonly List<string> CallLog = new List<string>();

		/// <summary>When true, <see cref="Open"/> raises an error instead of parsing.</summary>
		public bool FailNextOpen { get; set; }

		/// <summary>When false, <see cref="Open"/> never raises BackendMediaParsed
		/// (the load hangs until cancelled).</summary>
		public bool AutoParseOnOpen { get; set; } = true;

		public bool Initialized { get; private set; }

		public bool Opened { get; private set; }

		public VideoSource? OpenedSource { get; private set; }

		public bool Disposed { get; private set; }

		#endregion

		#region IVideoPlayerBackend

		public void Initialize()
		{
			CallLog.Add("Initialize");

			Initialized = true;
		}

		public void Open(VideoSource source)
		{
			CallLog.Add("Open");

			Opened = true;

			OpenedSource = source;

			if (FailNextOpen)
			{
				FailNextOpen = false;

				BackendError?.Invoke(
					this,
					new BackendErrorEventArgs("Mock open failure", isFatal: true));

				return;
			}

			if (AutoParseOnOpen)
				BackendMediaParsed?.Invoke(this, EventArgs.Empty);
		}

		public void Close()
		{
			CallLog.Add("Close");

			Opened = false;

			CurrentTimeMs = 0;
		}

		public void Play() => CallLog.Add("Play");

		public void Pause() => CallLog.Add("Pause");

		public void Stop() => CallLog.Add("Stop");

		public void SetTime(long milliseconds)
		{
			CallLog.Add($"SetTime:{milliseconds}");

			CurrentTimeMs = milliseconds;
		}

		public long GetTime() => CurrentTimeMs;

		public long GetLength() => LengthMs;

		public void SetRate(float rate) => Rate = rate;

		public void SetVolume(int percent) => VolumePercent = percent;

		public void SetMute(bool muted) => IsMuted = muted;

		public bool TryLockLatestFrame(out VideoFrameHandle handle)
		{
			handle = default;

			return false; // The mock never decodes real frames.
		}

		public void CopyLockedFrame(VideoFrameHandle handle, Span<byte> destination)
		{
		}

		public void UnlockFrame(VideoFrameHandle handle)
		{
		}

		public IReadOnlyList<TrackInfo> GetAudioTracks() => AudioTrackList;

		public IReadOnlyList<TrackInfo> GetSubtitleTracks() => SubtitleTrackList;

		public void SetAudioTrack(int backendId) => LastAudioTrackId = backendId;

		public void SetSubtitleTrack(int backendId) => LastSubtitleTrackId = backendId;

		public void Dispose()
		{
			Disposed = true;
		}

		#endregion

		#region Scripted event raisers

		public void RaiseMediaParsed() => BackendMediaParsed?.Invoke(this, EventArgs.Empty);

		public void RaiseEndReached() => BackendEndReached?.Invoke(this, EventArgs.Empty);

		public void RaiseError(string message, bool isFatal)
			=> BackendError?.Invoke(this, new BackendErrorEventArgs(message, isFatal));

		public void RaiseVideoTrackChanged() => BackendVideoTrackChanged?.Invoke(this, EventArgs.Empty);

		public void RaiseBuffering(float progress) => BackendBuffering?.Invoke(this, progress);

		public void RaiseFrameReady() => BackendFrameReady?.Invoke(this, EventArgs.Empty);

		public void RaisePlaying() => BackendPlaying?.Invoke(this, EventArgs.Empty);

		public void RaisePaused() => BackendPaused?.Invoke(this, EventArgs.Empty);

		public void RaiseStopped() => BackendStopped?.Invoke(this, EventArgs.Empty);

		public void RaiseTrackListChanged() => BackendTrackListChanged?.Invoke(this, EventArgs.Empty);

		#endregion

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
	}
}
