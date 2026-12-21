using System;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using UnityEngine;
using UnityEngine.Rendering;

using ImGuiNET;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// GPU-accelerated screenspace overlay ImGui renderer.
	/// Draws directly on screen using Unity's OnGUI, similar to editor window but for runtime.
	/// Much faster than SDL software renderer for complex UIs.
	///
	/// Supports two rendering modes (configurable in inspector):
	/// - Fullscreen mode (default): Wraps content in a fullscreen container window
	/// - Windowed mode: Lets content create its own windows freely
	///
	/// ⚠️ WARNING: This is experimental and may be unstable on some systems.
	/// If you experience crashes, use AImGuiScreenspaceOverlayRenderer (SDL version) instead.
	/// </summary>
	public abstract class AImGuiScreenspaceOverlayGPURenderer
		: MonoBehaviour
	{
		[Header("Rendering Settings")]
		[SerializeField]
		private bool useScreenResolution = true;

		[SerializeField]
		private int customWidth = 1920;

		[SerializeField]
		private int customHeight = 1080;

		[Header("Canvas Scaler (Scale With Screen Size)")]
		[SerializeField]
		private bool useCanvasScaler = true;

		[SerializeField]
		private Vector2 referenceResolution = new Vector2(
			1920,
			1080);

		[SerializeField]
		[Range(0f, 1f)]
		private readonly float matchWidthOrHeight = 0f; // 0 = width, 1 = height

		[Header("Display Mode")]
		[SerializeField]
		private EImGuiRenderMode renderMode = EImGuiRenderMode.FULLSCREEN;

		[Header("Debug")]
		[SerializeField]
		private bool debugShowCursor = false;

		[SerializeField]
		private bool debugShowBorders = false;

		protected ImGuiCustomController imguiController;

		protected ImGuiRuntimeInput inputProcessor;

		protected ImGuiCommandBufferRenderer gpuRenderer;

		private RenderTexture renderTarget;

		private int currentWidth;

		private int currentHeight;

		protected IImGuiDrawable drawable;

		// Debug cursor tracking
		private UnityEngine.Vector2 debugCursorPos;

		private bool debugCursorActive;

		private Rect debugScreenRect;

		protected ILogger logger;

		protected virtual void Awake()
		{
			InitializeLogger();

			// Determine initial resolution
			UpdateResolution();

			// Initialize ImGui
			InitializeImGui();

			// Create render texture
			CreateRenderTexture();
		}

		protected virtual void OnDestroy()
		{
			CleanupImGui();

			CleanupRenderTexture();
		}

		private void InitializeLogger()
		{
			logger = LoggerFactoryUnity.BuildDefaultUnityLogger(
				GetType());
		}

		private void UpdateResolution()
		{
			// Always use custom resolution for ImGui coordinate space
			// Canvas scaler handles screen fitting separately
			currentWidth = customWidth;

			currentHeight = customHeight;
		}

		private void InitializeImGui()
		{
			imguiController = new ImGuiCustomController(
				currentWidth,
				currentHeight);

			inputProcessor = new ImGuiRuntimeInput();

			try
			{
				gpuRenderer = new ImGuiCommandBufferRenderer(
					logger);

				gpuRenderer.InitializeFontTexture(
					imguiController.IO);
			}
			catch (System.Exception e)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Failed to initialize GPU renderer: {e.Message}");
			}
		}

		private void CleanupImGui()
		{
			gpuRenderer?.Dispose();

			imguiController?.Shutdown();
		}

		private void CreateRenderTexture()
		{
			renderTarget = new RenderTexture(
				currentWidth,
				currentHeight,
				0,
				RenderTextureFormat.ARGB32)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
			};

			renderTarget.Create();
		}

		private void CleanupRenderTexture()
		{
			if (renderTarget != null)
			{
				renderTarget.Release();

				Destroy(renderTarget);

				renderTarget = null;
			}
		}

		private float CalculateCanvasScale()
		{
			if (!useCanvasScaler)
			{
				return 1f;
			}

			float screenWidth = Screen.width;

			float screenHeight = Screen.height;

			// Calculate scale based on match width or height
			float logWidth = Mathf.Log(
				screenWidth / referenceResolution.x,
				2f);

			float logHeight = Mathf.Log(
				screenHeight / referenceResolution.y,
				2f);

			float logWeightedAverage = Mathf.Lerp(
				logWidth,
				logHeight,
				matchWidthOrHeight);

			return Mathf.Pow(
				2f,
				logWeightedAverage);
		}

		private Rect CalculateScreenRect()
		{
			// Calculate canvas scale factor
			float canvasScale = CalculateCanvasScale();

			// Calculate scaled UI dimensions
			float scaledWidth = referenceResolution.x * canvasScale;

			float scaledHeight = referenceResolution.y * canvasScale;

			// Center the scaled rect on screen
			float x = (Screen.width - scaledWidth) * 0.5f;

			float y = (Screen.height - scaledHeight) * 0.5f;

			return new Rect(
				x,
				y,
				scaledWidth,
				scaledHeight);
		}

		protected virtual void Update()
		{
			// Not initialized (or already shut down) — never flood the console.
			if (imguiController == null)
				return;

			// Check for resolution changes (custom resolution only)
			if (customWidth != currentWidth
				|| customHeight != currentHeight)
			{
				currentWidth = customWidth;

				currentHeight = customHeight;

				// Recreate render texture
				CleanupRenderTexture();

				CreateRenderTexture();

				// Update ImGui context
				imguiController
					.IO
					.DisplaySize = new System.Numerics.Vector2(
						currentWidth,
						currentHeight);
			}

			// Process screen-rect input for overlay with canvas scaler
			Rect screenRect = CalculateScreenRect();

			debugScreenRect = screenRect; // Store for debug visualization

			bool hitUI = inputProcessor.ProcessScreenRectInput(
				imguiController.IO,
				screenRect,
				currentWidth,
				currentHeight);

			// Track cursor for debug visualization
			var mousePos = imguiController
				.IO
				.MousePos;

			debugCursorPos = new UnityEngine.Vector2(
				mousePos.X,
				mousePos.Y);

			debugCursorActive = hitUI;

			// Update ImGui
			imguiController.Update(
				Time.deltaTime,
				currentWidth,
				currentHeight);

			// Build UI
			imguiController.BeginFrame();

			BuildUI();

			imguiController.Render();

			// Render with GPU
			RenderWithGPU();
		}

		private void RenderWithGPU()
		{
			if (gpuRenderer == null
				|| renderTarget == null)
			{
				return;
			}

			try
			{
				// Set render texture as active for immediate rendering
				RenderTexture previous = RenderTexture.active;

				RenderTexture.active = renderTarget;

				// Clear to transparent - allows seeing through to game view
				GL.Clear(
					true,
					true,
					new Color(
						1f,
						1f,
						1f,
						0f));

				// Render ImGui draw data IMMEDIATELY to the active render texture
				// The GPU renderer uses immediate mode rendering (Graphics.DrawMeshNow)
				gpuRenderer.RenderDrawData(
					imguiController.GetDrawData(),
					currentWidth,
					currentHeight);

				// Restore previous render texture
				RenderTexture.active = previous;
			}
			catch (System.Exception e)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Error in GPU rendering: {e.Message}\\n{e.StackTrace}");
			}
		}

		protected virtual void OnGUI()
		{
			if (renderTarget == null)
			{
				return;
			}

			// Calculate the screen rect for canvas scaler
			Rect screenRect = CalculateScreenRect();

			// Convert to GUI space (Y-flipped)
			Rect guiRect = new Rect(
				screenRect.x,
				Screen.height - screenRect.y - screenRect.height,
				screenRect.width,
				screenRect.height);

			// Draw texture in the scaled rect
			GUI.DrawTexture(
				guiRect,
				renderTarget,
				ScaleMode.StretchToFill,
				true); // alphaBlend = true for transparency support

			// Draw border debug visualization
			if (debugShowBorders)
			{
				Texture2D borderTex = Texture2D.whiteTexture;

				float borderThickness = 2f;

				// Draw border lines
				// Top
				GUI.DrawTexture(
					new Rect(
						guiRect.x,
						guiRect.y,
						guiRect.width,
						borderThickness),
					borderTex,
					ScaleMode.StretchToFill,
					true,
					0,
					Color.cyan,
					0,
					0);

				// Bottom
				GUI.DrawTexture(
					new Rect(
						guiRect.x,
						guiRect.y + guiRect.height - borderThickness,
						guiRect.width,
						borderThickness),
					borderTex,
					ScaleMode.StretchToFill,
					true,
					0,
					Color.cyan,
					0,
					0);

				// Left
				GUI.DrawTexture(
					new Rect(
						guiRect.x,
						guiRect.y,
						borderThickness,
						guiRect.height),
					borderTex,
					ScaleMode.StretchToFill,
					true,
					0,
					Color.cyan,
					0,
					0);

				// Right
				GUI.DrawTexture(
					new Rect(
						guiRect.x + guiRect.width - borderThickness,
						guiRect.y,
						borderThickness,
						guiRect.height),
					borderTex,
					ScaleMode.StretchToFill,
					true,
					0,
					Color.cyan,
					0,
					0);
			}

			// Draw cursor debug visualization
			if (debugShowCursor
				&& debugCursorActive)
			{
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
							customWidth,
							customHeight));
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
		/// Register a custom texture for use in ImGui.
		/// </summary>
		public void RegisterTexture(
			IntPtr textureId,
			Texture texture)
		{
			gpuRenderer.RegisterTexture(
				textureId,
				texture);
		}

		/// <summary>
		/// Change the resolution of the rendered UI (only works if useScreenResolution is false).
		/// </summary>
		public void SetCustomResolution(
			int width,
			int height)
		{
			if (useScreenResolution)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning("Cannot set custom resolution when useScreenResolution is enabled");

				return;
			}

			customWidth = width;

			customHeight = height;
		}
	}
}
