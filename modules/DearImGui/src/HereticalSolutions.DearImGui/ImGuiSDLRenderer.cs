using System;
using System.Runtime.InteropServices;
using ImGuiNET;
using Silk.NET.Maths;
using Silk.NET.SDL;
using Color = Silk.NET.SDL.Color;
using Texture = Silk.NET.SDL.Texture;

namespace HereticalSolutions.DearImGui
{
	public unsafe class ImGuiSDLRenderer
	{
		protected readonly Sdl sdl;

		public Sdl SDL { get => sdl; }

		public ImGuiSDLRenderer()
		{
			sdl = Sdl.GetApi();
		}

		public void InitializeContext(
			ImGuiSDLRenderingContext renderingContext,
			ImGuiCustomController imguiController,
			int screenWidth,
			int screenHeight)
		{
			// Make sure the controller's ImGui context is the globally
			// current one before doing anything that may read/write ImGui
			// state. This protects against another controller (e.g. a
			// second editor window) being current at this point.
			imguiController.MakeCurrent();

			renderingContext.InitializeSurface(
				sdl,
				screenWidth,
				screenHeight);

			if (renderingContext.Surface == null)
			{
				throw new Exception("SDL surface creation failed: " + SDL_GetError());
			}

			renderingContext.RetrieveFontAtlas(
				imguiController.IO);

			renderingContext.CreateSoftwareRenderer(
				sdl);

			renderingContext.FeedFontAtlasToSDL(
				sdl,
				imguiController.IO);
		}

		public void UpdateContext(
			ImGuiSDLRenderingContext renderingContext,
			ImGuiCustomController imguiController,
			int screenWidth,
			int screenHeight)
		{
			imguiController.MakeCurrent();

			renderingContext.UpdateSurfaceDimensions(
				sdl,
				imguiController.IO,
				screenWidth,
				screenHeight);
		}

		public void Shutdown(
			ImGuiSDLRenderingContext renderingContext)
		{
			renderingContext?.Shutdown(
				sdl);
		}

		public void ClearFrame(
			ImGuiCustomController imguiController,
			ImGuiSDLRenderingContext renderingContext)
		{
			// Render with SDL software renderer
			// Set the draw color
			var clearColor = imguiController.BackgroundColor;

			sdl.SetRenderDrawColor(
				renderingContext.SoftwareRenderer,
				(byte)(clearColor.X * 255),
				(byte)(clearColor.Y * 255),
				(byte)(clearColor.Z * 255),
				(byte)(clearColor.W * 255));

			// Clear the entire rendering target
			sdl.RenderClear(
				renderingContext.SoftwareRenderer);
		}

		public void DrawCursor(
			ImGuiCustomController imguiController)
		{
			// ImGui.GetForegroundDrawList() reads from the global current
			// context, so ensure our controller's context is current first.
			imguiController.MakeCurrent();

			// Draw the mouse cursor manually
			var drawList = ImGui.GetForegroundDrawList();

			uint color = imguiController
				.IO
				.MouseDown[0]
				? 0xFF00FF00
				: 0xFFFFFFFF; // green if left pressed, white otherwise

			drawList.AddCircleFilled(
				imguiController
					.IO
					.MousePos,
				5f,
				color);
		}

		public unsafe void Render(
			Renderer* renderer,
			Surface* surface,
			ImDrawDataPtr drawData)
		{
			if (drawData.CmdListsCount == 0 || renderer == null || surface == null)
			{
				return;
			}

			// framebuffer/backbuffer size
			int fbWidth = surface->W;

			int fbHeight = surface->H;

			// DisplayPos and scaling (for multi-viewport / HiDPI)
			var dispPos = drawData.DisplayPos;                    // usually (0,0) but not always

			var fbScale = drawData.FramebufferScale;              // fallback: io.DisplayFramebufferScale

			for (int n = 0; n < drawData.CmdListsCount; n++)
			{
				var cmdList = drawData.CmdLists[n];

				var vtxBuffer = cmdList.VtxBuffer;

				var idxBuffer = cmdList.IdxBuffer;

				// Allocate temporary buffers
				float* xy = stackalloc float[vtxBuffer.Size * 2];

				Color* colors = stackalloc Color[vtxBuffer.Size];

				float* uv = stackalloc float[vtxBuffer.Size * 2];

				for (int i = 0; i < vtxBuffer.Size; i++)
				{
					var v = vtxBuffer[i];

					// transform positions into framebuffer-relative coordinates
					float px = (v
						.pos
						.X - dispPos.X) * fbScale.X;

					float py = (v
						.pos
						.Y - dispPos.Y) * fbScale.Y;

					xy[(i * 2) + 0] = px;

					xy[(i * 2) + 1] = py;

					// colors (ImGui is ABGR, SDL expects RGBA)
					colors[i] = new Color
					{
						R = (byte)(v.col & 0xFF),
						G = (byte)((v.col >> 8) & 0xFF),
						B = (byte)((v.col >> 16) & 0xFF),
						A = (byte)((v.col >> 24) & 0xFF),
					};

					// UVs (flip Y for SDL top-left origin)
					uv[(i * 2) + 0] = v
						.uv
						.X;

					uv[(i * 2) + 1] = v
						.uv
						.Y; // Not needed anymore -> //1.0f - v.uv.Y;
				}

				int idxOffset = 0;

				for (int cmd_i = 0; cmd_i < cmdList.CmdBuffer.Size; cmd_i++)
				{
					var pcmd = cmdList.CmdBuffer[cmd_i];

					// Clip rectangle (clamped to surface size)
					var clip = pcmd.ClipRect;

					// compute clip rect in framebuffer coords (subtract DisplayPos, apply scale)
					float clipX = (clip.X - dispPos.X) * fbScale.X;

					float clipY = (clip.Y - dispPos.Y) * fbScale.Y;

					float clipZ = (clip.Z - dispPos.X) * fbScale.X;

					float clipW = (clip.W - dispPos.Y) * fbScale.Y;

					int x = Math.Max(
						0,
						(int)MathF.Floor(clipX));

					int y = Math.Max(
						0,
						(int)MathF.Floor(clipY));

					int w = Math.Max(
						0,
						(int)MathF.Ceiling(clipZ) - x);

					int h = Math.Max(
						0,
						(int)MathF.Ceiling(clipW) - y);

					if (x >= fbWidth || y >= fbHeight || w <= 0 || h <= 0)
					{
						idxOffset += (int)pcmd.ElemCount;

						continue;
					}

					if (x + w > fbWidth)
					{
						w = fbWidth - x;
					}

					if (y + h > fbHeight)
					{
						h = fbHeight - y;
					}

					Rectangle<int> rect = new Rectangle<int>(
						x,
						y,
						w,
						h);

					// sdl.SetClipRect(surface, &rect);
					// sdl.RenderSetClipRect(renderer, &rect);

					// Bound texture
					Texture* texture = (Texture*)pcmd.TextureId;

					if (texture == null)
					{
						idxOffset += (int)pcmd.ElemCount;

						continue;
					}

					int numVertices = vtxBuffer.Size;

					// Advance index buffer pointer correctly
					fixed (ushort* indices = &idxBuffer[idxOffset])
					{
						sdl.RenderGeometryRaw(
							renderer,
							texture,
							xy,
							2 * sizeof(float),
							colors,
							sizeof(Color),
							uv,
							2 * sizeof(float),
							numVertices,
							indices,
							(int)pcmd.ElemCount,
							sizeof(ushort));
					}

					idxOffset += (int)pcmd.ElemCount;
				}
			}

			// Reset clip rect
			// sdl.SetClipRect(surface, null);
			// sdl.RenderSetClipRect(renderer, null);
		}

		private string SDL_GetError()
		{
			unsafe
			{
				byte* errPtr = sdl.GetError();

				if (errPtr == null)
				{
					return "Unknown SDL error";
				}

				return Marshal.PtrToStringUTF8((IntPtr)errPtr) ?? "Unknown SDL error";
			}
		}
	}
}
