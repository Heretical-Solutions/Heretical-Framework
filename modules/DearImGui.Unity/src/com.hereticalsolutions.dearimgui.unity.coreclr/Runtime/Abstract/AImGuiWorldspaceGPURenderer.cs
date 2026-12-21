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
	/// GPU-accelerated worldspace ImGui renderer using Unity's CommandBuffer.
	/// Much faster than SDL software renderer for complex UIs.
	///
	/// Supports two rendering modes (configurable in inspector):
	/// - Fullscreen mode (default): Wraps content in a fullscreen container window
	/// - Windowed mode: Lets content create its own windows freely
	///
	/// ⚠️ WARNING: This is experimental and may be unstable on some systems.
	/// If you experience crashes, use AImGuiWorldspaceRenderer (SDL version) instead.
	/// </summary>
	[RequireComponent(typeof(MeshRenderer))]
	[RequireComponent(typeof(MeshFilter))]
	[RequireComponent(typeof(MeshCollider))]
	public abstract class AImGuiWorldspaceGPURenderer
		: MonoBehaviour
	{
		[Header("Rendering Settings")]
		[SerializeField]
		private int resolutionWidth = 1024;

		[SerializeField]
		private int resolutionHeight = 768;

		[SerializeField]
		private Camera targetCamera;

		[SerializeField]
		private Camera renderCamera; // Optional dedicated camera for rendering

		[SerializeField]
		private Color backgroundColor = new Color(
			0,
			0,
			0,
			1.0f);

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

		protected ImGuiCommandBufferRenderer gpuRenderer;

		private RenderTexture renderTarget;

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

			// Create render target and material
			CreateRenderResources();
		}

		protected virtual void OnDestroy()
		{
			CleanupImGui();

			CleanupRenderResources();
		}

		private void InitializeLogger()
		{
			logger = LoggerFactoryUnity.BuildDefaultUnityLogger(
				GetType());
		}

		private void InitializeImGui()
		{
			imguiController = new ImGuiCustomController(
				resolutionWidth,
				resolutionHeight);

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

				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("Falling back to SDL software renderer. Consider using AImGuiWorldspaceRenderer instead.");

				throw;
			}
		}

		private void CleanupImGui()
		{
			gpuRenderer?.Dispose();

			imguiController?.Shutdown();
		}

		private void CreateRenderResources()
		{
			// Create render texture
			renderTarget = new RenderTexture(
				resolutionWidth,
				resolutionHeight,
				0,
				RenderTextureFormat.ARGB32)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
			};

			renderTarget.Create();

			// Create unlit opaque material to display RenderTexture
			// (alpha blending happens WITHIN the RenderTexture, not when displaying it)
			renderMaterial = new Material(Shader.Find("Unlit/Texture"))
			{
				mainTexture = renderTarget,
			};

			// Apply material
			meshRenderer.material = renderMaterial;

			// Setup render camera if needed
			if (renderCamera == null)
			{
				GameObject camObj = new GameObject("ImGuiRenderCamera");

				camObj
					.transform
					.SetParent(transform);

				renderCamera = camObj.AddComponent<Camera>();

				renderCamera.enabled = false;

				renderCamera.clearFlags = CameraClearFlags.SolidColor;

				renderCamera.backgroundColor = new Color(
					0,
					0,
					0,
					0);

				renderCamera.orthographic = true;

				renderCamera.orthographicSize = resolutionHeight / 2f;

				renderCamera.nearClipPlane = -1;

				renderCamera.farClipPlane = 1;

				renderCamera.targetTexture = renderTarget;
			}
		}

		private void CleanupRenderResources()
		{
			if (renderTarget != null)
			{
				renderTarget.Release();

				Destroy(renderTarget);

				renderTarget = null;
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

			// Render with GPU
			RenderWithGPU();
		}

		private void RenderWithGPU()
		{
			if (renderTarget == null
				|| gpuRenderer == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("GPU renderer resources not initialized!");

				return;
			}

			try
			{
				// Set render texture as active for immediate rendering
				RenderTexture previous = RenderTexture.active;

				RenderTexture.active = renderTarget;

				GL.Clear(
					true,
					true,
					GetBackgroundColor());

				// Render ImGui draw data IMMEDIATELY to the active render texture
				// The GPU renderer now uses immediate mode rendering (Graphics.DrawMeshNow)
				gpuRenderer.RenderDrawData(
					imguiController.GetDrawData(),
					resolutionWidth,
					resolutionHeight);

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

		private Color GetBackgroundColor()
		{
			// Use the configured solid background color (configurable in Inspector)
			return backgroundColor;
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

			// Recreate render target
			if (renderTarget != null)
			{
				renderTarget.Release();

				Destroy(renderTarget);
			}

			renderTarget = new RenderTexture(
				resolutionWidth,
				resolutionHeight,
				0,
				RenderTextureFormat.ARGB32)
			{
				filterMode = FilterMode.Point,
			};

			renderTarget.Create();

			renderMaterial.mainTexture = renderTarget;

			if (renderCamera != null)
			{
				renderCamera.orthographicSize = resolutionHeight / 2f;

				renderCamera.targetTexture = renderTarget;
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
