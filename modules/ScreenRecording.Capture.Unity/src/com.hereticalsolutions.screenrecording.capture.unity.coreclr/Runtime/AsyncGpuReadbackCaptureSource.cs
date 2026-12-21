using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HereticalSolutions.ScreenRecording.Capture
{
	/// <summary>
	/// Captures timestamped <see cref="IVideoFrame"/>s from a Unity <see cref="Camera"/>
	/// using <see cref="AsyncGPUReadback"/> (asynchronous, non-stalling).
	///
	/// Threading model (verified against Unity 6000): Unity rendering APIs are
	/// <b>main-thread only</b> — <see cref="Camera.Render"/> throws off the main
	/// thread. So this source must be <b>pumped from the main thread</b>: the caller
	/// (editor update in EditMode, or a <c>WaitForEndOfFrame</c> coroutine in
	/// PlayMode) calls <see cref="PumpMainThread"/> each tick. Pumping renders the
	/// frame into a private <see cref="RenderTexture"/>, issues an async readback,
	/// and stamps the shared-clock timestamp at request time. The readback completes
	/// on the next pump (so encoding never blocks the main thread), the pixels are
	/// vertically flipped (Unity RT origin is bottom-left) and packed into a pooled
	/// frame pushed via <see cref="ICaptureSource.FrameReady"/>.
	///
	/// Because the capture camera is rendered explicitly, this works in EditMode as
	/// well as PlayMode — the EditMode tests pump it from an editor-update loop.
	/// </summary>
	public sealed class AsyncGpuReadbackCaptureSource
		: ICaptureSource, IMainThreadPumped
	{
		private readonly FramePool framePool;
		private readonly RecordingClock clock;

		private GameObject cameraObject;
		private Camera captureCamera;
		private RenderTexture renderTexture;

		private IVideoSettings settings;
		private CaptureSourceKind kind;

		private bool capturing;
		private bool disposed;

		// Optional camera whose view the capture camera mirrors each pump (the player's
		// view). When null, the capture camera renders whatever its own transform sees.
		private Camera sourceCamera;

		// Readback state: one request in flight at a time.
		private AsyncGPUReadbackRequest pendingRequest;
		private bool requestInFlight;
		private long pendingPts;

		// Reusable flip buffer (no per-frame allocation).
		private byte[] flipBuffer;

		// Reusable raw readback copy buffer (no per-frame allocation).
		private byte[] rawBuffer;

		public bool IsAvailable
		{
			get { return SystemInfo.supportsAsyncGPUReadback; }
		}

		public bool IsCapturing
		{
			get { return capturing; }
		}

		public CaptureSourceKind Kind
		{
			get { return kind; }
		}

		public Camera CaptureCamera
		{
			get { return captureCamera; }
		}

		public RenderTexture TargetTexture
		{
			get { return renderTexture; }
		}

		public event Action<IVideoFrame> FrameReady;

		public AsyncGpuReadbackCaptureSource(FramePool framePool, RecordingClock clock)
		{
			this.framePool = framePool ?? throw new ArgumentNullException(nameof(framePool));
			this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
		}

		/// <inheritdoc/>
		public ValueTask InitializeAsync(IVideoSettings settings, CancellationToken ct)
		{
			ThrowIfDisposed();

			if (settings == null)
			{
				throw new ArgumentNullException(nameof(settings));
			}

			this.settings = settings;

			int width = settings.Resolution.Width;
			int height = settings.Resolution.Height;

			renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
			{
				name = "ScreenRecording CaptureRT",
				antiAliasing = 1,
			};
			renderTexture.Create();

			cameraObject = new GameObject("ScreenRecording CaptureCamera");
			cameraObject.hideFlags = HideFlags.HideAndDontSave;
			captureCamera = cameraObject.AddComponent<Camera>();
			captureCamera.targetTexture = renderTexture;
			captureCamera.enabled = false; // we Render() manually
			captureCamera.clearFlags = CameraClearFlags.SolidColor;
			captureCamera.backgroundColor = Color.black;
			captureCamera.allowHDR = false;

			kind = settings.CaptureRegion.IsFullScreen
				? CaptureSourceKind.Camera
				: CaptureSourceKind.Region;

			return default;
		}

		/// <summary>
		/// Sets a camera whose view the capture camera mirrors each pump (so the
		/// recording shows what that camera — typically the player's main camera —
		/// sees). Pass null to capture the capture camera's own transform.
		/// </summary>
		public void SetSourceCamera(Camera source)
		{
			sourceCamera = source;
		}

		/// <summary>Mirrors another camera's view (for Camera/GameView capture).</summary>
		public void MirrorCamera(Camera source)
		{
			if (source == null || captureCamera == null)
			{
				return;
			}

			captureCamera.transform.SetPositionAndRotation(
				source.transform.position, source.transform.rotation);
			captureCamera.fieldOfView = source.fieldOfView;
			captureCamera.nearClipPlane = source.nearClipPlane;
			captureCamera.farClipPlane = source.farClipPlane;
			captureCamera.cullingMask = source.cullingMask;
			captureCamera.clearFlags = source.clearFlags;
			captureCamera.backgroundColor = source.backgroundColor;
		}

		/// <inheritdoc/>
		public ValueTask StartCaptureAsync(CancellationToken ct)
		{
			ThrowIfDisposed();

			if (renderTexture == null)
			{
				throw new InvalidOperationException("Capture source not initialized.");
			}

			capturing = true;
			return default;
		}

		/// <inheritdoc/>
		public ValueTask StopCaptureAsync(CancellationToken ct)
		{
			capturing = false;
			return default;
		}

		/// <summary>
		/// Pumps capture from the <b>main thread</b>. Call once per editor update
		/// (EditMode) or per end-of-frame (PlayMode coroutine). Completes the previous
		/// readback (pushing its frame) and issues the next one. No-op unless capturing.
		/// </summary>
		public void PumpMainThread()
		{
			if (!capturing || disposed || renderTexture == null)
			{
				return;
			}

			// 1. Complete the in-flight readback once it's done (produce its frame).
			//    Never overwrite a request that's still in flight.
			if (requestInFlight)
			{
				if (Application.isPlaying)
				{
					// PlayMode: a frame has elapsed, so it's almost always done. If not,
					// skip issuing a new request this frame and retry next pump.
					if (!pendingRequest.done)
					{
						return;
					}

					CompletePendingRequest();
				}
				else
				{
					// EditMode: no player loop drives readbacks, so block to complete.
					CompletePendingRequest();
				}
			}

			// 2. Issue a new readback only when nothing is in flight.
			if (!requestInFlight)
			{
				if (sourceCamera != null)
				{
					MirrorCamera(sourceCamera);
				}

				captureCamera.Render();

				long pts = clock.NowTicks;
				pendingRequest = AsyncGPUReadback.Request(renderTexture, 0, TextureFormat.RGBA32);
				pendingPts = pts;
				requestInFlight = true;
			}
		}

		private void CompletePendingRequest()
		{
			// In PlayMode a full frame has elapsed since the request was issued, so the
			// readback is almost always done — complete it WITHOUT blocking. In EditMode
			// there is no player loop to drive readbacks, so we must block to complete.
			if (Application.isPlaying)
			{
				if (!pendingRequest.done)
				{
					return; // not ready yet; complete it on a later pump (no stall).
				}
			}
			else
			{
				pendingRequest.WaitForCompletion();
			}

			requestInFlight = false;

			if (pendingRequest.hasError)
			{
				return;
			}

			int width = settings.Resolution.Width;
			int height = settings.Resolution.Height;
			const int bpp = 4;
			int frameBytes = width * height * bpp;

			var data = pendingRequest.GetData<byte>();
			if (!data.IsCreated || data.Length < frameBytes)
			{
				return;
			}

			IVideoFrame frame = RentFilledFrame(data, width, height, bpp, frameBytes, pendingPts);
			if (frame != null)
			{
				FrameReady?.Invoke(frame);
			}
		}

		private IVideoFrame RentFilledFrame(
			Unity.Collections.NativeArray<byte> data,
			int width, int height, int bpp, int frameBytes, long pts)
		{
			var frame = framePool.Rent(
				frameBytes, width, height, PixelFormat.RGBA32,
				width * bpp, pts, clock.TimeBase);

			try
			{
				// Copy the whole readback into a reusable managed buffer in ONE memcpy,
				// then flip rows with Buffer.BlockCopy (fast). No per-byte loop and no
				// per-row allocation — the per-byte loop was the main-thread cost that
				// tanked the framerate.
				if (flipBuffer == null || flipBuffer.Length < frameBytes)
				{
					flipBuffer = new byte[frameBytes];
				}

				// Reuse a second buffer for the raw copy so we never alias the readback.
				if (rawBuffer == null || rawBuffer.Length < frameBytes)
				{
					rawBuffer = new byte[frameBytes];
				}

				data.CopyTo(rawBuffer); // single native->managed memcpy

				int rowBytes = width * bpp;
				for (int y = 0; y < height; y++)
				{
					int srcRow = (height - 1 - y) * rowBytes;
					Buffer.BlockCopy(rawBuffer, srcRow, flipBuffer, y * rowBytes, rowBytes);
				}

				frame.FillFrom(flipBuffer);
			}
			catch
			{
				frame.Dispose();
				return null;
			}

			return frame;
		}

		/// <inheritdoc/>
		public ValueTask DisposeAsync()
		{
			if (disposed)
			{
				return default;
			}

			disposed = true;
			capturing = false;
			requestInFlight = false;

			if (cameraObject != null)
			{
				Object.DestroyImmediate(cameraObject);
				cameraObject = null;
				captureCamera = null;
			}

			if (renderTexture != null)
			{
				renderTexture.Release();
				Object.DestroyImmediate(renderTexture);
				renderTexture = null;
			}

			return default;
		}

		private void ThrowIfDisposed()
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(AsyncGpuReadbackCaptureSource));
			}
		}
	}
}
