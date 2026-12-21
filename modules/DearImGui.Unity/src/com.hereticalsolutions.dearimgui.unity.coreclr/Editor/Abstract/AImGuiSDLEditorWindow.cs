using System;
using System.Runtime.InteropServices;

using UnityEditor;
using UnityEngine;

using ImGuiNET;

using Event = UnityEngine.Event;
using EventType = UnityEngine.EventType;
using ScaleMode = UnityEngine.ScaleMode;

namespace HereticalSolutions.DearImGui.Unity
{
	public abstract unsafe class AImGuiSDLEditorWindow
		: EditorWindow
	{
		private const int DEFAULTWIDTH = 800;

		private const int DEFAULTHEIGHT = 600;

		protected EImGuiRenderMode renderMode = EImGuiRenderMode.FULLSCREEN;

		protected ImGuiCustomController imguiController;

		protected ImGuiUnityInput inputProcessor;

		protected ImGuiSDLRenderer renderer;

		protected ImGuiSDLRenderingContext renderingContext;

		protected Texture2D unityTexture;

		protected IImGuiDrawable drawable;

		#region Debug

		protected bool debugDrawCursor = false;

		protected bool debugExportFramesIntoRenderTexture = false;

		protected RenderTexture debugRenderTexture;

		private const string DEBUGRENDERTEXTUREASSETPATH = "Assets/SDL_FrameRenderTexture.renderTexture";

		#endregion

		protected virtual void OnEnable()
		{
			renderer = new ImGuiSDLRenderer();

			int screenWidth = position.width > 0
				? (int)position.width
				: DEFAULTWIDTH;

			int screenHeight = position.height > 0
				? (int)position.height
				: DEFAULTHEIGHT;

			imguiController = new ImGuiCustomController(
				screenWidth,
				screenHeight);

			inputProcessor = new ImGuiUnityInput();

			renderingContext = new ImGuiSDLRenderingContext();

			renderer.InitializeContext(
				renderingContext,
				imguiController,
				screenWidth,
				screenHeight);

			unityTexture = new Texture2D(
				screenWidth,
				screenHeight,
				TextureFormat.RGBA32,
				false);

			#region Debug

			if (debugExportFramesIntoRenderTexture)
			{
				debugRenderTexture = GetOrCreateDebugRenderTexture(
					screenWidth,
					screenHeight);

				ResizeDebugRenderTexture(
					screenWidth,
					screenHeight);
			}

			#endregion
		}

		protected virtual void OnDisable()
		{
			// Ensure OUR ImGui context is the current one while we tear
			// the rendering context down. The SDL rendering context itself
			// no longer reaches into ImGui's global state (it uses locally
			// cached pointers), but if another editor window's context is
			// currently active and gets accidentally touched during
			// shutdown, ImGui can corrupt that other window. Making our
			// context current first keeps any incidental ImGui.* calls
			// scoped to the context we are about to destroy.
			imguiController?.MakeCurrent();

			renderer?.Shutdown(
				renderingContext);

			if (unityTexture != null)
			{
				DestroyImmediate(
					unityTexture);

				unityTexture = null;
			}

			imguiController?.Shutdown();
		}

		protected virtual void OnGUI()
		{
			// CRITICAL when multiple ImGui-based editor windows exist:
			// ImGui keeps the "current context" in a process-global
			// variable. Unity calls OnGUI on each window separately, and
			// whichever window was last in BeginFrame() left ITS context
			// as the global current one. We must re-bind OUR controller's
			// context at the very top of every OnGUI tick so all
			// subsequent ImGui.* calls (input processing via IO writes,
			// NewFrame, Render, GetDrawData, etc.) hit the correct
			// per-window context instead of cross-talking.
			imguiController.MakeCurrent();

			#region Inputs

			inputProcessor.ProcessInput(
				Event.current,
				imguiController);

			#endregion

			if (Event
				.current
				.type != EventType.Repaint)
			{
				return;
			}

			#region Resize

			// Domain reloads leave the C# wrapper pointing at a destroyed native
			// texture (OnDisable may not have run cleanly). Unity's overloaded ==/!=
			// already treat a destroyed-but-referenced object as null, so a plain
			// null check is sufficient — but only if the field is actually Unity's
			// Texture2D (not a raw reference that survived serialization).
			if (unityTexture == null)
			{
				int initWidth = position.width > 0
					? (int)position.width
					: DEFAULTWIDTH;

				int initHeight = position.height > 0
					? (int)position.height
					: DEFAULTHEIGHT;

				unityTexture = new Texture2D(
					initWidth,
					initHeight,
					TextureFormat.RGBA32,
					false);
			}

			int screenWidth = position.width > 0
				? (int)position.width
				: DEFAULTWIDTH;

			int screenHeight = position.height > 0
				? (int)position.height
				: DEFAULTHEIGHT;

			if (unityTexture.width != screenWidth
				|| unityTexture.height != screenHeight)
			{
				renderer.UpdateContext(
					renderingContext,
					imguiController,
					screenWidth,
					screenHeight);

				/*
				//Obsolete
				unityTexture.Resize(
					screenWidth,
					screenHeight);
				*/

				unityTexture.Reinitialize(
					screenWidth,
					screenHeight);

				#region Debug

				if (debugExportFramesIntoRenderTexture)
				{
					ResizeDebugRenderTexture(
						screenWidth,
						screenHeight);
				}

				#endregion
			}

			#endregion

			#region ImGui update & render

			imguiController.Update(
				1f / 60f,
				screenWidth,
				screenHeight);

			imguiController.BeginFrame();

			BuildUI();

			#region Debug

			if (debugDrawCursor)
			{
				renderer.DrawCursor(
					imguiController);
			}

			#endregion

			imguiController.Render();

			#endregion

			#region SDL render

			// Render into SDL surface
			/*
			//Render with custom rasterization
			renderer.Render(
				surface,
				ImGui.GetDrawData(),

				imguiController.FontAtlas,
				imguiController.FontAtlasWidth,
				imguiController.FontAtlasHeight,
				imguiController.FontAtlasBPP);
			*/

			renderer.ClearFrame(
				imguiController,
				renderingContext);

			renderer.Render(
				renderingContext.SoftwareRenderer,
				renderingContext.Surface,
				imguiController.GetDrawData());

			#endregion

			#region Unity render

			// copy surface bytes -> Unity texture (with channel reorder)
			CopySurfaceToUnityTexture();

			#region Debug

			if (debugExportFramesIntoRenderTexture)
			{
				UpdateDebugRenderTexture(
					unityTexture);
			}

			#endregion

			/*
			//Test font atlas
			Texture2D fontTex = new Texture2D(
				imguiController.FontAtlasWidth,
				imguiController.FontAtlasHeight,
				TextureFormat.RGBA32,
				false);

			fontTex.LoadRawTextureData(imguiController.FontAtlas);

			fontTex.Apply();

			GUI.DrawTexture(
				new Rect(
					0,
					0,
					imguiController.FontAtlasWidth,
					imguiController.FontAtlasHeight),
				fontTex);

			logger
			.Prepare(
				GetType(),
				ESeverity.VERBOSE)
			.Log("Font atlas size: "
				+ imguiController.FontAtlasWidth + "x" + imguiController.FontAtlasHeight
				+ " BPP=" + imguiController.FontAtlasBPP);
			*/

			// draw texture stretched to window
			GUI.DrawTexture(
				new Rect(
					0,
					0,
					screenWidth,
					screenHeight),
				unityTexture,
				ScaleMode.ScaleToFit,
				false);

			// keep updating
			Repaint();

			#endregion
		}

		protected virtual void BuildUI()
		{
			if (drawable == null)
			{
				return;
			}

			if (drawable is IImGuiWindowDrawable windowDrawable)
			{
				if (renderMode == EImGuiRenderMode.FULLSCREEN)
				{
					// Fullscreen mode: Wrap content in fullscreen container
					ImGuiFullscreenHelper.BeginFullscreen(
						windowDrawable.WindowTitle,
						windowDrawable.WindowFlags,
						new System.Numerics.Vector2(
							unityTexture.width,
							unityTexture.height));
				}

				windowDrawable.Draw(
					renderMode);

				if (renderMode == EImGuiRenderMode.FULLSCREEN)
				{
					ImGuiFullscreenHelper.EndFullscreen();
				}
			}
			else
			{
				drawable?.Draw();
			}
		}

		private void CopySurfaceToUnityTexture()
		{
			if (renderingContext.Surface == null
				|| unityTexture == null)
			{
				return;
			}

			int pitch = renderingContext.Surface->Pitch;

			int height = renderingContext.Surface->H;

			int width = renderingContext.Surface->W;

			int size = pitch * height;

			byte[] buf = new byte[size];

			Marshal.Copy(
				new IntPtr(renderingContext.Surface->Pixels),
				buf,
				0,
				size);

			// SDL surface is BGRA, Unity wants RGBA and flipped vertically
			byte[] final = new byte[width * height * 4];

			for (int y = 0; y < height; y++)
			{
				int srcRow = y * pitch;

				int dstRow = (height - 1 - y) * width * 4; // flip vertically

				for (int x = 0; x < width; x++)
				{
					int src = srcRow + (x * 4);

					int dst = dstRow + (x * 4);

					byte b = buf[src + 0];

					byte g = buf[src + 1];

					byte r = buf[src + 2];

					byte a = buf[src + 3];

					final[dst + 0] = r;

					final[dst + 1] = g;

					final[dst + 2] = b;

					final[dst + 3] = a;
				}
			}

			unityTexture.LoadRawTextureData(final);

			unityTexture.Apply();
		}

		#region Debug

		public static RenderTexture GetOrCreateDebugRenderTexture(
			int width,
			int height)
		{
			// Try to load existing asset
			var renderTexture = AssetDatabase.LoadAssetAtPath<RenderTexture>(
				DEBUGRENDERTEXTUREASSETPATH);

			if (renderTexture == null)
			{
				// Create new RenderTexture asset
				renderTexture = new RenderTexture(
					width,
					height,
					0,
					RenderTextureFormat.ARGB32)
				{
					name = "SDL_FrameRenderTexture",
				};

				renderTexture.Create();

				AssetDatabase.CreateAsset(
					renderTexture,
					DEBUGRENDERTEXTUREASSETPATH);

				AssetDatabase.SaveAssets();

				AssetDatabase.Refresh();
			}
			else
			{
				// Ensure dimensions are correct
				if (renderTexture.width != width
					|| renderTexture.height != height)
				{
					renderTexture.Release();

					renderTexture.width = width;

					renderTexture.height = height;

					renderTexture.Create();

					EditorUtility.SetDirty(renderTexture);

					AssetDatabase.SaveAssets();
				}
			}

			return renderTexture;
		}

		private void ResizeDebugRenderTexture(
			int width,
			int height)
		{
			// Ensure dimensions are correct
			if (debugRenderTexture.width != width
				|| debugRenderTexture.height != height)
			{
				debugRenderTexture.Release();

				debugRenderTexture.width = width;

				debugRenderTexture.height = height;

				debugRenderTexture.Create();

				EditorUtility.SetDirty(debugRenderTexture);

				AssetDatabase.SaveAssets();
			}
		}

		private void UpdateDebugRenderTexture(
			Texture2D frameTexture)
		{
			if (debugRenderTexture == null
				|| frameTexture == null)
			{
				return;
			}

			RenderTexture.active = debugRenderTexture;

			Graphics.Blit(
				frameTexture,
				debugRenderTexture);

			RenderTexture.active = null;
		}

		#endregion
	}
}
