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
	/// Renders DearImGui on a screenspace plane (Canvas mode: Screen Space - Camera).
	/// Uses screen-rect bounds to detect user interaction and positions plane relative to camera.
	///
	/// Supports two rendering modes (configurable in inspector):
	/// - Fullscreen mode (default): Wraps content in a fullscreen container window
	/// - Windowed mode: Lets content create its own windows freely.
	/// </summary>
	[RequireComponent(typeof(MeshRenderer))]
	[RequireComponent(typeof(MeshFilter))]
	public abstract unsafe class AImGuiScreenspaceCameraRenderer
		: MonoBehaviour
	{
		[Header("Rendering Settings")]
		[SerializeField]
		private int resolutionWidth = 1920;

		[SerializeField]
		private int resolutionHeight = 1080;

		[SerializeField]
		private Camera targetCamera;

		[SerializeField]
		private float distanceFromCamera = 10f;

		[SerializeField]
		private bool autoScaleToScreen = true;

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
		private bool debugDrawRaycast = false;

		[SerializeField]
		private bool debugShowCursor = false;

		[SerializeField]
		private bool debugShowBorders = false;

		protected ImGuiCustomController imguiController;

		protected ImGuiRuntimeInput inputProcessor;

		protected ImGuiSDLRenderer renderer;

		protected ImGuiSDLRenderingContext renderingContext;

		private Texture2D renderTexture;

		private Material renderMaterial;

		private MeshRenderer meshRenderer;

		private MeshFilter meshFilter;

		protected IImGuiDrawable drawable;

		// Debug cursor tracking
		private UnityEngine.Vector2 debugCursorPos;

		private bool debugCursorActive;

		private Rect debugScreenRect;

		protected ILogger logger;

		protected virtual void Awake()
		{
			InitializeLogger();

			// Get or create required components
			meshRenderer = GetComponent<MeshRenderer>();

			meshFilter = GetComponent<MeshFilter>();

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

			// Position and scale plane
			PositionPlane();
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
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
			};

			// Create unlit transparent material
			renderMaterial = new Material(Shader.Find("Unlit/Transparent"))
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

		private void PositionPlane()
		{
			if (targetCamera == null)
			{
				return;
			}

			// Position plane in front of camera
			transform.position = targetCamera
				.transform
				.position +
					(targetCamera
						.transform
						.forward * distanceFromCamera);

			// Face camera
			transform.rotation = targetCamera
				.transform
				.rotation;

			if (autoScaleToScreen)
			{
				// Calculate scaled screen rect
				Rect screenRect = CalculateScreenRect();

				// Convert screen rect size to world space size at the plane distance
				// Get the world space point at the top and bottom of the screen rect
				Vector3 bottomLeft = targetCamera.ScreenToWorldPoint(new Vector3(
					screenRect.x,
					screenRect.y,
					distanceFromCamera));

				Vector3 topRight = targetCamera.ScreenToWorldPoint(new Vector3(
					screenRect.x + screenRect.width,
					screenRect.y + screenRect.height,
					distanceFromCamera));

				float worldWidth = Vector3.Distance(
					targetCamera.ScreenToWorldPoint(new Vector3(
						screenRect.x,
						screenRect.y + (screenRect.height / 2),
						distanceFromCamera)),
					targetCamera.ScreenToWorldPoint(new Vector3(
						screenRect.x + screenRect.width,
						screenRect.y + (screenRect.height / 2),
						distanceFromCamera)));

				float worldHeight = Vector3.Distance(
					targetCamera.ScreenToWorldPoint(new Vector3(
						screenRect.x + (screenRect.width / 2),
						screenRect.y,
						distanceFromCamera)),
					targetCamera.ScreenToWorldPoint(new Vector3(
						screenRect.x + (screenRect.width / 2),
						screenRect.y + screenRect.height,
						distanceFromCamera)));

				// Create or update quad to match screen size
				CreateQuadMesh(
					worldWidth,
					worldHeight);
			}
		}

		private void CreateQuadMesh(
			float width,
			float height)
		{
			Mesh mesh = new Mesh
			{
				name = "ImGuiScreenspacePlane",
			};

			// Create vertices
			Vector3[] vertices = new Vector3[4]
			{
				new Vector3(
					-width / 2,
					-height / 2,
					0),
				new Vector3(
					width / 2,
					-height / 2,
					0),
				new Vector3(
					-width / 2,
					height / 2,
					0),
				new Vector3(
					width / 2,
					height / 2,
					0),
			};

			// Create UVs
			Vector2[] uvs = new Vector2[4]
			{
				new Vector2(
					0,
					0),
				new Vector2(
					1,
					0),
				new Vector2(
					0,
					1),
				new Vector2(
					1,
					1),
			};

			// Create triangles
			int[] triangles = new int[6]
			{
				0, 2, 1,
				2, 3, 1,
			};

			mesh.vertices = vertices;

			mesh.uv = uvs;

			mesh.triangles = triangles;

			mesh.RecalculateNormals();

			mesh.RecalculateBounds();

			meshFilter.mesh = mesh;
		}

		protected virtual void LateUpdate()
		{
			// Keep plane facing camera and at correct position
			PositionPlane();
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
			if (targetCamera == null)
			{
				return new Rect(
					0,
					0,
					0,
					0);
			}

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
			// Calculate screen rect for the plane
			Rect screenRect = CalculateScreenRect();

			// Process input with screen-rect bounds (no physics collider needed)
			debugScreenRect = screenRect; // Store for debug visualization

			bool hitUI = inputProcessor.ProcessScreenRectInput(
				imguiController.IO,
				screenRect,
				resolutionWidth,
				resolutionHeight);

			// Track cursor for debug visualization
			var mousePos = imguiController
				.IO
				.MousePos;

			debugCursorPos = new UnityEngine.Vector2(
				mousePos.X,
				mousePos.Y);

			debugCursorActive = hitUI;

			if (debugDrawRaycast
				&& hitUI)
			{
				// Draw debug rect
				Debug.DrawLine(
					targetCamera.ScreenToWorldPoint(new UnityEngine.Vector3(
						screenRect.xMin,
						screenRect.yMin,
						distanceFromCamera)),
					targetCamera.ScreenToWorldPoint(new UnityEngine.Vector3(
						screenRect.xMax,
						screenRect.yMin,
						distanceFromCamera)),
					Color.cyan);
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

			// Reposition with new aspect ratio
			PositionPlane();
		}

		/// <summary>
		/// Change the distance from camera.
		/// </summary>
		public void SetDistanceFromCamera(float distance)
		{
			distanceFromCamera = distance;

			PositionPlane();
		}

		protected virtual void OnGUI()
		{
			// Draw border debug visualization
			if (debugShowBorders)
			{
				Texture2D borderTex = Texture2D.whiteTexture;

				float borderThickness = 2f;

				// Convert rect to GUI space (Y-flipped)
				Rect guiRect = new Rect(
					debugScreenRect.x,
					Screen.height - debugScreenRect.y - debugScreenRect.height,
					debugScreenRect.width,
					debugScreenRect.height);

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
