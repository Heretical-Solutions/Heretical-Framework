using System;
using System.Runtime.InteropServices;
using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.WebBrowser.UI;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.WebBrowser.UI.Unity
{
	/// <summary>
	/// Worldspace renderer for the web browser.
	/// Attach this to a GameObject to display the browser in 3D world space.
	/// Renders both ImGui UI controls and the browser content to a texture.
	/// </summary>
	[RequireComponent(typeof(MeshRenderer))]
	[RequireComponent(typeof(MeshFilter))]
	[RequireComponent(typeof(MeshCollider))]
	public class WebBrowserWorldspaceGPURenderer
		: AImGuiWorldspaceGPURenderer
	{
		[Header("Browser Settings")]
		[SerializeField]
		private int browserWidth = 1024;

		[SerializeField]
		private int browserHeight = 768;

		[Header("Update Settings")]
		[SerializeField]
		private float renderInterval = 0.1f; // Render every 0.1 seconds

		private IWebBrowser browser;

		private BrowserContent browserContent;

		private Texture2D browserTexture;

		private IntPtr browserTexturePtr;

		private readonly float timeSinceLastRender = 0f;

		[SerializeField]
		private Texture2D debugTexture;

		/// <inheritdoc/>
		protected override void Awake()
		{
			// Initialize ImGui base
			base.Awake();

			InitializeBrowser();
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			base.Update();
		}

		private void InitializeBrowser()
		{
			if (browser != null
				&& browser.IsInitialized)
			{
				return;
			}

			try
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						"Initializing web browser");

				browser = WebBrowserFactory.CreateBrowser(
					(uint)browserWidth,
					(uint)browserHeight,
					logger);

				if (browser == null)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							"Failed to create browser instance");

					return;
				}

				if (!browser.Initialize())
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							"Failed to initialize browser");

					return;
				}

				// Create browser texture
				CreateBrowserTexture();

				// Subscribe to page loaded event to re-render when content changes
				browser.PageLoaded += OnPageLoaded;

				// Create ImGui content
				browserContent = new BrowserContent(
					browser,
					imguiController.IO,
					logger);

				browserContent.SetBrowserTexture(
					browserTexturePtr);

				// Subscribe to render requests (e.g., when scrolling)
				browserContent.RenderRequested += RenderBrowserToTexture;

				drawable = browserContent;

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						"Browser initialized successfully");

				// Initial render
				RenderBrowserToTexture();
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Browser initialization failed: {ex.Message}");

				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Browser initialization failed: {ex}");
			}
		}

		private void CreateBrowserTexture()
		{
			// Create texture for browser content
			browserTexture = new Texture2D(
				browserWidth,
				browserHeight,
				TextureFormat.RGBA32,
				false)
			{
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
			};

			// Get native texture pointer for ImGui
			browserTexturePtr = browserTexture.GetNativeTexturePtr();

			// Register texture with GPU renderer so ImGui can find it
			if (gpuRenderer != null)
			{
				RegisterTexture(
					browserTexturePtr,
					browserTexture);

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						$"Registered browser texture with GPU renderer: {browserTexturePtr}");
			}
			else
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						"GPU renderer not found, cannot register browser texture");
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log(
					$"Created browser texture: {browserWidth}x{browserHeight}");
		}

		private void OnPageLoaded(
			object sender,
			DocumentLoadedEventArgs e)
		{
			if (e.Success)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						"Page loaded successfully, rendering to texture");

				RenderBrowserToTexture();
			}
			else
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Page load failed: {e.Error}");
			}
		}

		private void RenderBrowserToTexture()
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log("RenderBrowserToTexture called");

			if (browser == null
				|| !browser.IsInitialized
				|| browserTexture == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning("Cannot render - browser not ready");

				return;
			}

			try
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Rendering browser at scroll position: {browser.ScrollY}");

				// Get rendered pixels from browser
				byte[] pixels = browser.Render();

				if (pixels != null
					&& pixels.Length > 0)
				{
					// Upload to texture
					// Blitz returns RGBA in row-major order, which is what Unity expects
					browserTexture.LoadRawTextureData(pixels);

					browserTexture.Apply();

					logger
						.Prepare(
							GetType(),
							ESeverity.INFO)
						.Log(
							$"Texture updated with {pixels.Length} bytes");

					debugTexture = browserTexture;
				}
				else
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							"Render returned null or empty pixels");
				}
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Browser render failed: {ex.Message}");
			}
		}

		/// <inheritdoc/>
		protected override void OnDestroy()
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log(
					"Destroying web browser renderer");

			// Unsubscribe from events
			if (browser != null)
			{
				browser.PageLoaded -= OnPageLoaded;
			}

			// Clean up browser texture
			if (browserTexture != null)
			{
				Destroy(browserTexture);

				browserTexture = null;
			}

			if (browser != null
				&& browser.IsInitialized)
			{
				try
				{
					browser.Dispose();
				}
				catch (Exception ex)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"Error disposing browser: {ex.Message}");
				}
			}

			browser = null;

			base.OnDestroy();
		}

		// Public API

		/// <summary>
		/// Navigate to a URL.
		/// </summary>
		public void NavigateTo(
			string url)
		{
			if (browser != null
				&& browser.IsInitialized)
			{
				browser.NavigateToUrl(url);
			}
			else
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						"Browser not initialized");
			}
		}

		/// <summary>
		/// Load HTML content directly.
		/// </summary>
		public void LoadHtml(
			string html)
		{
			if (browser != null
				&& browser.IsInitialized)
			{
				browser.LoadHtml(html);
			}
			else
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						"Browser not initialized");
			}
		}

		/// <summary>
		/// Get the underlying browser instance.
		/// </summary>
		/// <returns></returns>
		public IWebBrowser GetBrowser()
		{
			return browser;
		}

		/// <summary>
		/// Set the browser render interval.
		/// </summary>
		public void SetRenderInterval(float interval)
		{
			renderInterval = Mathf.Max(
				0.016f,
				interval); // Min 60fps
		}
	}
}
