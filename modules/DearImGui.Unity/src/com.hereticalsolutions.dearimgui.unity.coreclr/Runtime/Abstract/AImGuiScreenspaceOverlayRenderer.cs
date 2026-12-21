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
	/// Renders DearImGui as a screenspace overlay (Canvas mode: Screen Space - Overlay).
	/// Draws directly on screen using Unity's OnGUI, similar to editor window but for runtime.
	///
	/// Supports two rendering modes (configurable in inspector):
	/// - Fullscreen mode (default): Wraps content in a fullscreen container window
	/// - Windowed mode: Lets content create its own windows freely.
	/// </summary>
	public abstract unsafe class AImGuiScreenspaceOverlayRenderer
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

		protected ImGuiSDLRenderer renderer;

		protected ImGuiSDLRenderingContext renderingContext;

		private Texture2D renderTexture;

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
			renderer = new ImGuiSDLRenderer();

			imguiController = new ImGuiCustomController(
				currentWidth,
				currentHeight);

			inputProcessor = new ImGuiRuntimeInput();

			renderingContext = new ImGuiSDLRenderingContext();

			renderer.InitializeContext(
				renderingContext,
				imguiController,
				currentWidth,
				currentHeight);
		}

		private void CleanupImGui()
		{
			renderer?.Shutdown(
				renderingContext);

			imguiController?.Shutdown();
		}

		private void CreateRenderTexture()
		{
			renderTexture = new Texture2D(
				currentWidth,
				currentHeight,
				TextureFormat.RGBA32,
				false)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
			};
		}

		private void CleanupRenderTexture()
		{
			if (renderTexture != null)
			{
				Destroy(renderTexture);

				renderTexture = null;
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
			// Check for resolution changes (custom resolution only)
			if (customWidth != currentWidth
				|| customHeight != currentHeight)
			{
				currentWidth = customWidth;

				currentHeight = customHeight;

				renderer.UpdateContext(
					renderingContext,
					imguiController,
					currentWidth,
					currentHeight);

				renderTexture.Reinitialize(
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

		protected virtual void OnGUI()
		{
			if (renderTexture == null)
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
				renderTexture,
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
