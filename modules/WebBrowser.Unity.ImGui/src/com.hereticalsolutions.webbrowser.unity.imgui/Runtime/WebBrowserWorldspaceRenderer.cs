using System;
using System.Runtime.InteropServices;
using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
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
	public class WebBrowserWorldspaceRenderer
		: AImGuiWorldspaceRenderer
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

		private Texture2D browserTexture;

		private IntPtr browserTexturePtr;

		private float timeSinceLastRender = 0f;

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

			// Update browser rendering at intervals
			if (browser != null
				&& browser.IsInitialized)
			{
				timeSinceLastRender += Time.deltaTime;

				if (timeSinceLastRender >= renderInterval)
				{
					RenderBrowserToTexture();

					timeSinceLastRender = 0f;
				}
			}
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

				// Create ImGui content
				BrowserContent browserContent = new BrowserContent(
					browser,
					imguiController.IO,
					logger);

				browserContent.SetBrowserTexture(browserTexturePtr);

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

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log(
					$"Created browser texture: {browserWidth}x{browserHeight}");
		}

		private void RenderBrowserToTexture()
		{
			if (browser == null
				|| !browser.IsInitialized
				|| browserTexture == null)
			{
				return;
			}

			try
			{
				// Get rendered pixels from browser
				byte[] pixels = browser.Render();

				if (pixels != null
					&& pixels.Length > 0)
				{
					// Upload to texture
					// Blitz returns RGBA in row-major order, which is what Unity expects
					browserTexture.LoadRawTextureData(pixels);

					browserTexture.Apply();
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
