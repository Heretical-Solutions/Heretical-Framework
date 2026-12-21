using UnityEngine;

using HereticalSolutions.Profiling.Backends.Tracy;

namespace HereticalSolutions.Profiling.Unity
{
	/// <summary>
	/// Captures the game view and uploads it to Tracy so screenshots appear in
	/// the profiler's frame view next to the frame they were captured on.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Uploading an image every frame is expensive, so this helper throttles to
	/// a configurable interval and downsamples the image. Call
	/// <see cref="CaptureNow"/> from a key press or a trigger when you want a
	/// screenshot pinned to a specific moment.
	/// </para>
	/// <para>
	/// The native client requires BGRA/RGBA pixels at the requested size; this
	/// helper supplies them from <see cref="ScreenCapture.CaptureScreenshotIntoRenderTexture"/>.
	/// </para>
	/// </remarks>
	public sealed class TracyFrameImage
		: MonoBehaviour
	{
		[Tooltip("Seconds between automatic frame image uploads. 0 disables auto-capture.")]
		public float intervalSeconds = 0f;

		[Tooltip("Maximum width/height of the uploaded image. Larger images cost more bandwidth.")]
		public int maxResolution = 320;

		private float timer;

		private Texture2D readback;

		private RenderTexture scratch;

		private void Update()
		{
			if (intervalSeconds <= 0f)
				return;

			timer += Time.unscaledDeltaTime;

			if (timer < intervalSeconds)
				return;

			timer = 0f;

			CaptureNow();
		}

		/// <summary>
		/// Captures the current frame and uploads it to Tracy immediately.
		/// </summary>
		public void CaptureNow()
		{
			if (!TracyNative.IsAvailable || maxResolution <= 0)
				return;

			int w = Mathf.Max(1, maxResolution);
			int h = Mathf.Max(1, Mathf.RoundToInt(maxResolution * ((float)Screen.height / Mathf.Max(1, Screen.width))));

			if (scratch == null || scratch.width != w || scratch.height != h)
			{
				if (scratch != null)
					scratch.Release();

				scratch = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
			}

			if (readback == null || readback.width != w || readback.height != h)
			{
				readback = new Texture2D(w, h, TextureFormat.RGBA32, false);
			}

			ScreenCapture.CaptureScreenshotIntoRenderTexture(scratch);

			var previous = RenderTexture.active;
			RenderTexture.active = scratch;

			readback.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
			readback.Apply(false);

			RenderTexture.active = previous;

			try
			{
				byte[] pixels = readback.GetRawTextureData();

				unsafe
				{
					fixed (byte* ptr = pixels)
					{
						TracyNative.FrameImage(
							(System.IntPtr)ptr,
							(ushort)w,
							(ushort)h,
							offset: 0,
							flip: true);
					}
				}
			}
			catch (System.Exception)
			{
				// Frame images are a convenience; never let them break the game.
			}
		}

		private void OnDestroy()
		{
			if (scratch != null)
			{
				RenderTexture.ReleaseTemporary(scratch);
				scratch = null;
			}

			if (readback != null)
			{
				Destroy(readback);
				readback = null;
			}
		}
	}
}
