using System;
using System.Runtime.InteropServices;

using Silk.NET.SDL;

using HereticalSolutions.DearImGui;
using HereticalSolutions.VideoPlayer.Unity;

namespace HereticalSolutions.VideoPlayer.Unity.ImGui.Editor
{
	/// <summary>
	/// Texture source for the SDL editor window: copies decoded frames into an
	/// SDL streaming texture on the window's software renderer. Proves the
	/// <see cref="IVideoTextureSource"/> seam serves a non-GPU-DearImGui path
	/// (the SDL rasterizer reads <c>pcmd.TextureId</c> as a <c>Texture*</c>).
	///
	/// The software renderer is read fresh from the rendering context on every
	/// upload and the texture is recreated whenever the renderer pointer changes —
	/// the window's <c>UpdateSurfaceDimensions</c> (on resize, including first
	/// layout) destroys and recreates the renderer, so a cached pointer would go
	/// stale and silently fail texture creation.
	/// </summary>
	public sealed unsafe class SdlVideoTextureSource
		: IVideoTextureSource,
		  IDisposable
	{
		private readonly UnityVideoPlayerAdapter adapter;

		private readonly Sdl sdl;

		private readonly ImGuiSDLRenderingContext renderingContext;

		private Texture* texture;

		private Renderer* textureRenderer; // the renderer the texture was created on

		private int textureWidth;

		private int textureHeight;

		private byte[] frameScratch;

		private GCHandle scratchPin;

		private long lastUploadedFrame;

		private readonly Action<string> log;

		public SdlVideoTextureSource(
			UnityVideoPlayerAdapter adapter,
			Sdl sdl,
			ImGuiSDLRenderingContext renderingContext,
			Action<string> log = null)
		{
			this.adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
			this.sdl = sdl ?? throw new ArgumentNullException(nameof(sdl));
			this.renderingContext = renderingContext ?? throw new ArgumentNullException(nameof(renderingContext));

			this.log = log;

			adapter.VideoTextureSwapped += OnAdapterTextureSwapped;
		}

		private void OnAdapterTextureSwapped(object sender, EventArgs e)
		{
			// The adapter destroyed/recreated its textures (new load or dimension
			// change). Drop our SDL texture + watermark so the next frame uploads
			// into a fresh texture at the new size, not the old video's frame.
			// Defensive: never throw out of an event handler (the player's Loaded
			// invocation must not be destabilised by a texture teardown).
			try
			{
				DestroyTexture();
			}
			catch
			{
				texture = null;
			}

			lastUploadedFrame = 0;
		}

		#region IVideoTextureSource

		public IntPtr TextureId => (IntPtr)texture;

		public int Width => textureWidth;

		public int Height => textureHeight;

		public long FrameNumber => lastUploadedFrame;

		// Validity is about the SDL texture having a frame — independent of the
		// adapter's Unity-texture upload state (a separate texture path).
		public bool IsValid => texture != null && lastUploadedFrame > 0;

		#endregion

		/// <summary>
		/// Uploads the newest frame into the SDL texture. Call once per repaint,
		/// before the content draws.
		/// </summary>
		public void Upload()
		{
			if (adapter.Player.FrameNumber == 0)
				return;

			int width = adapter.Player.VideoWidth;
			int height = adapter.Player.VideoHeight;

			if (width <= 0 || height <= 0)
				return;

			if (!EnsureTexture(width, height))
				return;

			int byteCount = width * height * 4;

			if (frameScratch == null || frameScratch.Length != byteCount)
			{
				ReleaseScratch();

				frameScratch = new byte[byteCount];

				scratchPin = GCHandle.Alloc(frameScratch, GCHandleType.Pinned);
			}

			if (!adapter.Player.TryCopyCurrentFrame(frameScratch))
				return;

			sdl.UpdateTexture(
				texture,
				(Silk.NET.Maths.Rectangle<int>*)null,
				(void*)scratchPin.AddrOfPinnedObject(),
				width * 4);

			lastUploadedFrame = adapter.Player.FrameNumber;
		}

		private bool EnsureTexture(int width, int height)
		{
			// Read the renderer fresh each frame: the window recreates it on
			// resize, so a cached pointer goes stale and fails silently.
			Renderer* currentRenderer = renderingContext.SoftwareRenderer;

			if (currentRenderer == null)
			{
				log?.Invoke("[SdlVideoTextureSource] SoftwareRenderer is null");

				return false;
			}

			bool rendererChanged = textureRenderer != currentRenderer;

			bool sizeChanged = textureWidth != width || textureHeight != height;

			if (texture != null && !rendererChanged && !sizeChanged)
				return true;

			DestroyTexture();

			// The decoded frames are RGBA in memory (R,G,B,A byte order).
			// The SDL software renderer composites onto a surface whose byte order
			// on little-endian is B,G,R,A (see ImGuiSDLRenderingContext), and the
			// SDL rasterizer reads the texture with R/B swapped relative to the
			// GPU path — so we use ABGR8888 here to land the same colors as the
			// Unity GPU texture (which uses RGBA8888) produces.
			texture = sdl.CreateTexture(
				currentRenderer,
				Sdl.PixelformatAbgr8888,
				(int)TextureAccess.Streaming,
				width,
				height);

			if (texture == null)
			{
				log?.Invoke(
					$"[SdlVideoTextureSource] CreateTexture failed ({width}x{height})");

				return false;
			}

			textureRenderer = currentRenderer;

			textureWidth = width;

			textureHeight = height;

			lastUploadedFrame = 0;

			return true;
		}

		private void DestroyTexture()
		{
			if (texture != null)
			{
				// Only destroy via SDL if the texture's renderer is still alive.
				// The window recreates the renderer on resize; destroying a
				// texture whose renderer is already gone is undefined behaviour
				// (and was the crash vector). A stale texture is abandoned, not
				// destroyed — the dead renderer owns its memory and is gone anyway.
				if (textureRenderer != null
					&& textureRenderer == renderingContext.SoftwareRenderer)
				{
					sdl.DestroyTexture(texture);
				}

				texture = null;
			}

			textureRenderer = null;

			textureWidth = 0;

			textureHeight = 0;
		}

		private void ReleaseScratch()
		{
			if (scratchPin.IsAllocated)
				scratchPin.Free();

			frameScratch = null;
		}

		public void Dispose()
		{
			adapter.VideoTextureSwapped -= OnAdapterTextureSwapped;

			DestroyTexture();

			ReleaseScratch();
		}
	}
}
