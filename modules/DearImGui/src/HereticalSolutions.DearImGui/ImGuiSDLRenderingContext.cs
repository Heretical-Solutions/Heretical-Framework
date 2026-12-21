using System;
using System.Runtime.InteropServices;

using ImGuiNET;

using Silk.NET.SDL;

namespace HereticalSolutions.DearImGui
{
	public unsafe class ImGuiSDLRenderingContext
	{
		#region Renderer

		public Renderer* SoftwareRenderer { get; private set; }

		#endregion

		#region Surface

		public Surface* Surface { get; private set; }

		#endregion

		#region Font atlas

		public byte[] FontAtlas { get; private set; }

		public int FontAtlasWidth { get; private set; }

		public int FontAtlasHeight { get; private set; }

		public int FontAtlasBPP { get; private set; }

		// NOTE: We intentionally cache the font texture pointer LOCALLY on
		// this context instead of reading it from ImGui.GetIO().Fonts.TexID.
		// Reading TexID via the static ImGui.GetIO() API depends on ImGui's
		// global "current context" pointer, which is shared across ALL
		// controllers in the process. When two SDL editor windows exist,
		// the global current context can point to either controller's
		// context at any time, so going through ImGui.GetIO() would
		// randomly resolve to the wrong context's font texture (or to a
		// freed pointer during shutdown). The locally cached pointer is
		// owned by this rendering context and is therefore unambiguous.
		private Texture* fontTexture;

		public Texture* FontTexture => fontTexture;

		#endregion

		public void InitializeSurface(
			Sdl sdl,
			int screenWidth,
			int screenHeight)
		{
			// Create software surface (32-bit). You can switch to CreateRGBSurfaceWithFormat if you prefer.
			// Mask values chosen for ARGB -> memory typically B G R A on little-endian.
			Surface = sdl.CreateRGBSurface(
				0,
				screenWidth,
				screenHeight,
				32,
				0x00FF0000u,
				0x0000FF00u,
				0x000000FFu,
				0xFF000000u);
		}

		public void UpdateSurfaceDimensions(
			Sdl sdl,
			ImGuiIOPtr io,
			int screenWidth,
			int screenHeight)
		{
			sdl.FreeSurface(
				Surface);

			InitializeSurface(
				sdl,
				screenWidth,
				screenHeight);

			// Remember, reinitializing the surface is NOT enough
			// Software renderer is still referencing the old surface
			// and the font texture is created by the old renderer
			if (SoftwareRenderer != null)
			{
				sdl.DestroyRenderer(
					SoftwareRenderer);

				CreateSoftwareRenderer(
					sdl);
			}

			if (fontTexture != null)
			{
				sdl.DestroyTexture(
					fontTexture);

				fontTexture = null;

				FeedFontAtlasToSDL(
					sdl,
					io);
			}
		}

		public void CreateSoftwareRenderer(
			Sdl sdl)
		{
			SoftwareRenderer = sdl.CreateSoftwareRenderer(
				Surface);

			// Don't
			// sdl.SetRenderDrawBlendMode(
			//    SoftwareRenderer,
			//    BlendMode.Blend);
		}

		public void RetrieveFontAtlas(
			ImGuiIOPtr io)
		{
			unsafe
			{
				// Get font atlas pixels
				io
					.Fonts
					.GetTexDataAsRGBA32(
						out byte* pixels,
						out int width,
						out int height,
						out int bytesPerPixel);

				// Copy font pixels to a managed array for software rendering
				FontAtlas = new byte[width * height * bytesPerPixel];

				Marshal.Copy(
					new IntPtr(pixels),
					FontAtlas,
					0,
					FontAtlas.Length);

				FontAtlasWidth = width;

				FontAtlasHeight = height;

				FontAtlasBPP = bytesPerPixel;
			}
		}

		public void FeedFontAtlasToSDL(
			Sdl sdl,
			ImGuiIOPtr io)
		{
			unsafe
			{
				Surface* fontAtlasSurface = null;

				fixed (byte* ptr = &FontAtlas[0])
				{
					void* pixels = ptr;

					// pixels, width, height from ImGui font atlas
					/*
					fontAtlasSurface = sdl.CreateRGBSurfaceFrom(
						pixels,
						FontAtlasWidth,
						FontAtlasHeight,
						FontAtlasBPP * 8,
						FontAtlasWidth * FontAtlasBPP,
						0x00FF0000u,
						0x0000FF00u,
						0x000000FFu,
						0xFF000000u);
					*/

					// Alternative
					// *
					fontAtlasSurface = sdl.CreateRGBSurfaceFrom(
						pixels,
						FontAtlasWidth,
						FontAtlasHeight,
						32,
						FontAtlasWidth * 4,
						0x000000FF,
						0x0000FF00,
						0x00FF0000,
						0xFF000000);

					// */
				}

				fontTexture = sdl.CreateTextureFromSurface(
					SoftwareRenderer,
					fontAtlasSurface);

				sdl.FreeSurface(fontAtlasSurface);

				// Assign to ImGui via the explicit, context-bound IO pointer.
				// Do NOT use ImGui.GetIO() here: that resolves through the
				// global current-context pointer and can write the TexID
				// into a DIFFERENT controller's font atlas when multiple
				// controllers exist.
				io
					.Fonts
					.TexID = (IntPtr)fontTexture;
			}
		}

		public void Shutdown(
			Sdl sdl)
		{
			// Destroy our LOCALLY-owned font texture. Do NOT reach into
			// ImGui.GetIO().Fonts.TexID here: when multiple controllers
			// exist the global current context may not be ours, and we'd
			// either destroy another controller's texture or read a stale
			// pointer.
			if (fontTexture != null)
			{
				sdl.DestroyTexture(
					fontTexture);

				fontTexture = null;
			}

			var surface = Surface;

			if (surface != null)
			{
				sdl.FreeSurface(surface);

				Surface = null;
			}

			var softwareRenderer = SoftwareRenderer;

			if (softwareRenderer != null)
			{
				sdl.DestroyRenderer(
					softwareRenderer);

				SoftwareRenderer = null;
			}
		}
	}
}
