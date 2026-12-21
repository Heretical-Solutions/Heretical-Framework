namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// Explicit lifecycle state of an <see cref="IVideoPlayer"/>.
	/// The normative transition matrix is documented in
	/// plans/video_player_v2_ARCHITECTURE.md §3.
	/// </summary>
	public enum EVideoPlayerState
	{
		/// <summary>Constructed, <c>InitializeAsync</c> not yet completed.</summary>
		Uninitialized,

		/// <summary>Initialized, no media loaded.</summary>
		Idle,

		/// <summary><c>LoadAsync</c> in flight (open + parse + track probe).</summary>
		Loading,

		/// <summary>Media loaded, not playing (stopped or never started).</summary>
		Ready,

		/// <summary><c>Play</c> issued, backend opening the output.</summary>
		Opening,

		/// <summary>Actively playing.</summary>
		Playing,

		/// <summary>Paused (the backend's real paused state).</summary>
		Paused,

		/// <summary>Playing but starved (network); informational.</summary>
		Buffering,

		/// <summary>Terminal error until <c>ResetAsync</c> or a new <c>LoadAsync</c>.</summary>
		Failed,

		/// <summary>Disposed; terminal.</summary>
		Disposed,
	}
}
