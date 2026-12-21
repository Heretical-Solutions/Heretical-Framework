using System;
using System.Runtime.InteropServices;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using UnityEngine;

using ImGuiNET;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Renders DearImGui on a worldspace plane using SDL software renderer.
	/// Uses raycasts to detect user interaction.
	///
	/// Supports two rendering modes (configurable in inspector):
	/// - Fullscreen mode (default): Wraps content in a fullscreen container window
	/// - Windowed mode: Lets content create its own windows freely.
	/// </summary>
	[RequireComponent(typeof(MeshRenderer))]
	[RequireComponent(typeof(MeshFilter))]
	[RequireComponent(typeof(MeshCollider))]
	public abstract unsafe class AImGuiWorldspaceRenderer
		: MonoBehaviour
	{
		[Header("Rendering Settings")]
		[SerializeField]
		private int resolutionWidth = 1024;

		[SerializeField]
		private int resolutionHeight = 768;

		[SerializeField]
		private Camera targetCamera;

		[Header("Display Mode")]
		[SerializeField]
		private EImGuiRenderMode renderMode = EImGuiRenderMode.FULLSCREEN;

		[Header("Debug")]
		[SerializeField]
		private bool debugDrawRaycast = false;

		[SerializeField]
		private bool debugShowCursor = false;

		protected ImGuiCustomController imguiController;

		protected ImGuiRuntimeInput inputProcessor;

		protected ImGuiSDLRenderer renderer;

		protected ImGuiSDLRenderingContext renderingContext;

		private Texture2D renderTexture;

		private Material renderMaterial;

		private MeshCollider meshCollider;

		private MeshRenderer meshRenderer;

		protected IImGuiDrawable drawable;

		// Debug cursor tracking
		private UnityEngine.Vector2 debugCursorPos;

		private bool debugCursorActive;

		protected ILogger logger;

		protected virtual void Awake()
		{
			InitializeLogger();

			// Get or create required components
			meshCollider = GetComponent<MeshCollider>();

			meshRenderer = GetComponent<MeshRenderer>();

			// Ensure we have a camera reference
			if (targetCamera == null)
			{
				targetCamera = Camera.main;

				if (targetCamera == null)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError("No camera found!");
				}
			}

			// Initialize ImGui
			InitializeImGui();

			// Create material and texture
			CreateRenderMaterial();
		}

		protected virtual void OnDestroy()
		{
			CleanupImGui();

			CleanupRenderMaterial();
		}

		private void InitializeLogger()
		{
			logger = LoggerFactoryUnity.BuildDefaultUnityLogger(
				GetType());
		}

		private void InitializeImGui()
		{
			renderer = new ImGuiSDLRenderer();

			imguiController = new ImGuiCustomController(
				resolutionWidth,
				resolutionHeight);

			inputProcessor = new ImGuiRuntimeInput();

			renderingContext = new ImGuiSDLRenderingContext();

			renderer.InitializeContext(
				renderingContext,
				imguiController,
				resolutionWidth,
				resolutionHeight);
		}

		private void CleanupImGui()
		{
			renderer?.Shutdown(renderingContext);

			imguiController?.Shutdown();
		}

		private void CreateRenderMaterial()
		{
			// Create texture
			renderTexture = new Texture2D(
				resolutionWidth,
				resolutionHeight,
				TextureFormat.RGBA32,
				false)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
			};

			// Create unlit material
			renderMaterial = new Material(Shader.Find("Unlit/Texture"))
			{
				mainTexture = renderTexture,
			};

			// Apply material
			meshRenderer.material = renderMaterial;
		}

		private void CleanupRenderMaterial()
		{
			if (renderTexture != null)
			{
				Destroy(renderTexture);

				renderTexture = null;
			}

			if (renderMaterial != null)
			{
				Destroy(renderMaterial);

				renderMaterial = null;
			}
		}

		protected virtual void Update()
		{
			// Process input with raycasts
			bool hitUI = inputProcessor.ProcessRaycastInput(
				imguiController.IO,
				targetCamera,
				meshCollider,
				resolutionWidth,
				resolutionHeight,
				out UnityEngine.Vector2 localHitPoint);

			// Track cursor for debug visualization
			debugCursorPos = localHitPoint;

			debugCursorActive = hitUI;

			if (debugDrawRaycast
				&& hitUI)
			{
				Debug.DrawRay(
					targetCamera
						.transform
						.position,
					(transform.position - targetCamera.transform.position)
						.normalized* 100f,
					Color.green);
			}

			// Update ImGui
			imguiController.Update(
				Time.deltaTime,
				resolutionWidth,
				resolutionHeight);

			// Build UI
			imguiController.BeginFrame();

			BuildUI();

			imguiController.Render();

			// Render with SDL
			RenderToTexture();
		}

		private void RenderToTexture()
		{
			// Clear and render
			renderer.ClearFrame(
				imguiController,
				renderingContext);

			renderer.Render(
				renderingContext.SoftwareRenderer,
				renderingContext.Surface,
				imguiController.GetDrawData());

			// Copy SDL surface to Unity texture
			CopySurfaceToTexture();
		}

		private void CopySurfaceToTexture()
		{
			if (renderingContext.Surface == null
				|| renderTexture == null)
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

			renderTexture.LoadRawTextureData(final);

			renderTexture.Apply();
		}

		/// <summary>
		/// Override this method to build your UI.
		/// </summary>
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
							resolutionWidth,
							resolutionHeight));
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

		/// <summary>
		/// Change the resolution of the rendered UI.
		/// </summary>
		public void SetResolution(
			int width,
			int height)
		{
			if (resolutionWidth == width
				&& resolutionHeight == height)
			{
				return;
			}

			resolutionWidth = width;

			resolutionHeight = height;

			// Reinitialize
			renderer.UpdateContext(
				renderingContext,
				imguiController,
				resolutionWidth,
				resolutionHeight);

			renderTexture.Reinitialize(
				resolutionWidth,
				resolutionHeight);
		}

		protected virtual void OnGUI()
		{
			if (!debugShowCursor
				|| !debugCursorActive)
			{
				return;
			}

			// Draw cursor position debug info
			GUIStyle style = new GUIStyle();

			style
				.normal
				.textColor = Color.yellow;

			style.fontSize = 14;

			string cursorInfo = $"ImGui Cursor: ({debugCursorPos.x:F1}, {debugCursorPos.y:F1})";

			GUI.Label(
				new Rect(
					10,
					10,
					300,
					25),
				cursorInfo,
				style);

			// Draw crosshair at mouse position in screen space
			UnityEngine.Vector2 screenPos = Input.mousePosition;

			screenPos.y = Screen.height - screenPos.y; // Flip Y for GUI

			float crosshairSize = 10f;

			Texture2D crosshairTex = Texture2D.whiteTexture;

			// Horizontal line
			GUI.DrawTexture(
				new Rect(
					screenPos.x - crosshairSize,
					screenPos.y - 1,
					crosshairSize * 2,
					2),
				crosshairTex,
				ScaleMode.StretchToFill,
				true,
				0,
				Color.yellow,
				0,
				0);

			// Vertical line
			GUI.DrawTexture(
				new Rect(
					screenPos.x - 1,
					screenPos.y - crosshairSize,
					2,
					crosshairSize * 2),
				crosshairTex,
				ScaleMode.StretchToFill,
				true,
				0,
				Color.yellow,
				0,
				0);
		}
	}
}
