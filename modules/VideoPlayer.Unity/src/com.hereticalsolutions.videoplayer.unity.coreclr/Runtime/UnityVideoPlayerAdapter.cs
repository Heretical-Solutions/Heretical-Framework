using System;
using System.Threading;

using UnityEngine;

namespace HereticalSolutions.VideoPlayer.Unity
{
	/// <summary>
	/// Unity-side video player adapter. Owns the double-buffered
	/// <see cref="Texture2D"/> pair and the per-frame pump; the only UnityEngine
	/// consumer of frame data in the family.
	///
	/// Upload policy (ARCHITECTURE §7.1): at most one GPU upload per presented
	/// frame, and only when <see cref="Pump"/> observes a newer frame than the
	/// last upload — a paused or stopped player uploads nothing.
	///
	/// Implements <see cref="IVideoTextureSource"/>. <see cref="TextureId"/> is a
	/// <b>stable per-instance ID</b> (not the texture's instance ID — that changes
	/// on every double-buffer swap, which would make the renderer fall back to its
	/// font atlas on alternate frames). Hosts register the CURRENT
	/// <see cref="VideoTexture"/> under this ID, and re-register whenever
	/// <see cref="VideoTextureSwapped"/> fires.
	/// </summary>
	public sealed class UnityVideoPlayerAdapter
		: IDisposable,
		  IVideoTextureSource
	{
		private static long nextTextureId = 1;

		private readonly IVideoPlayer player;

		private readonly IntPtr textureId;

		private Texture2D frontBuffer;

		private Texture2D backBuffer;

		private long uploadedFrameNumber;

		private bool texturesDirty;

		public UnityVideoPlayerAdapter(IVideoPlayer player)
		{
			this.player = player ?? throw new ArgumentNullException(nameof(player));

			textureId = new IntPtr(
				Interlocked.Increment(ref nextTextureId));

			player.VideoTrackChanged += OnVideoTrackChanged;
			player.Loaded += OnLoaded;
		}

		/// <summary>The wrapped player.</summary>
		public IVideoPlayer Player => player;

		/// <summary>The front (displayable) texture. Its OBJECT changes on every swap —
		/// re-register it with the renderer whenever <see cref="VideoTextureSwapped"/> fires.</summary>
		public Texture2D VideoTexture => frontBuffer;

		/// <summary>The frame number last uploaded to the GPU.</summary>
		public long UploadedFrameNumber => uploadedFrameNumber;

		/// <summary>
		/// Raised when the front texture OBJECT changed — both on recreation
		/// (dimension change) and on every double-buffer swap. Hosts must
		/// re-register the current <see cref="VideoTexture"/> under
		/// <see cref="TextureId"/> each time.
		/// </summary>
		public event EventHandler VideoTextureSwapped;

		/// <summary>
		/// Drives the player (marshalling, loop fallback, FPS meter, reconnect)
		/// and performs at most one texture upload. Call once per frame from the
		/// consuming host.
		/// </summary>
		public void Pump()
		{
			player.Pump();

			// Teardown requested by Loaded/VideoTrackChanged (main thread now).
			if (texturesDirty)
			{
				texturesDirty = false;

				DestroyTextures();

				uploadedFrameNumber = -1; // force re-upload of the next frame

				VideoTextureSwapped?.Invoke(this, EventArgs.Empty);
			}

			// A load resets the player's FrameNumber to 0 while our watermark is
			// higher — detect the reset defensively too (covers any path that
			// misses the Loaded event).
			if (player.FrameNumber < uploadedFrameNumber)
				uploadedFrameNumber = -1;

			if (player.FrameNumber <= uploadedFrameNumber)
				return; // nothing newer presented → zero uploads

			EnsureTextures();

			if (backBuffer == null)
				return;

			// Copy the newest decoded frame into the back buffer and swap.
			int byteCount = backBuffer.width * backBuffer.height * 4;

			if (frameScratch == null || frameScratch.Length != byteCount)
				frameScratch = new byte[byteCount];

			if (!player.TryCopyCurrentFrame(frameScratch))
				return;

			backBuffer.LoadRawTextureData(frameScratch);

			backBuffer.Apply(false, false);

			Swap();

			uploadedFrameNumber = player.FrameNumber;

			VideoTextureSwapped?.Invoke(this, EventArgs.Empty);
		}

		private byte[] frameScratch;

		#region IVideoTextureSource

		/// <summary>
		/// Stable per-instance texture ID. Does NOT change on swap — the renderer
		/// resolves it through the texture registry to whatever
		/// <see cref="VideoTexture"/> is current.
		/// </summary>
		public IntPtr TextureId => textureId;

		public int Width => frontBuffer != null ? frontBuffer.width : 0;

		public int Height => frontBuffer != null ? frontBuffer.height : 0;

		public long FrameNumber => uploadedFrameNumber;

		public bool IsValid => frontBuffer != null && uploadedFrameNumber > 0;

		#endregion

		#region Internals

		private void EnsureTextures()
		{
			int width = player.VideoWidth;
			int height = player.VideoHeight;

			if (width <= 0 || height <= 0)
				return;

			if (frontBuffer != null
				&& frontBuffer.width == width
				&& frontBuffer.height == height)
				return;

			DestroyTextures();

			frontBuffer = CreateTexture(width, height);
			backBuffer = CreateTexture(width, height);

			// Treat recreation as a swap so hosts re-register the new objects.
			VideoTextureSwapped?.Invoke(this, EventArgs.Empty);
		}

		private void OnVideoTrackChanged(object sender, VideoTrackChangedEventArgs e)
		{
			// Dimensions changed mid-stream: mark for teardown so the next Pump
			// recreates them at the new size (no partial-size copies). The actual
			// Destroy is deferred to Pump (Unity main thread) — this event can
			// arrive on a non-main thread (Loaded continuation), and
			// UnityEngine.Object.Destroy must only run on the main thread.
			texturesDirty = true;
		}

		private void OnLoaded(object sender, VideoLoadedEventArgs e)
		{
			// New media loaded: the player's FrameNumber resets to 0, so the
			// upload watermark must reset too — otherwise the adapter would wait
			// for the new video's frame counter to overtake the old video's last
			// value, and the texture would keep showing the previous video's
			// final frame (the "stale frame on new load" bug). Texture teardown
			// is deferred to Pump (main thread) for the same reason as above.
			texturesDirty = true;
		}

		private static Texture2D CreateTexture(int width, int height)
		{
			return new Texture2D(
				width,
				height,
				TextureFormat.RGBA32,
				false)
			{
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
			};
		}

		private void Swap()
		{
			(frontBuffer, backBuffer) = (backBuffer, frontBuffer);
		}

		private void DestroyTextures()
		{
			if (frontBuffer != null)
			{
				UnityEngine.Object.DestroyImmediate(frontBuffer);

				frontBuffer = null;
			}

			if (backBuffer != null)
			{
				UnityEngine.Object.DestroyImmediate(backBuffer);

				backBuffer = null;
			}
		}

		#endregion

		#region IDisposable

		public void Dispose()
		{
			player.VideoTrackChanged -= OnVideoTrackChanged;
			player.Loaded -= OnLoaded;

			DestroyTextures();
		}

		#endregion
	}
}
