using System;
using System.Runtime.InteropServices;
using HereticalSolutions.Blitz;
using HereticalSolutions.Logging;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// High-level interface for the Blitz offscreen rendering browser.
	/// </summary>
	public class BlitzRenderer
		: IHTMLRenderer
	{
		private IntPtr context = IntPtr.Zero;

		private uint width;

		private uint height;

		private bool initialized = false;

		/// <summary>
		/// Initializes a new instance of the <see cref="BlitzRenderer"/> class.
		/// Create a new Blitz browser instance.
		/// </summary>
		/// <param name="width">Viewport width in pixels.</param>
		/// <param name="height">Viewport height in pixels.</param>
		public BlitzRenderer(
			uint width = 800,
			uint height = 600)
		{
			this.width = width;

			this.height = height;
		}

		#region IHTMLRenderer

		/// <summary>
		/// Event fired when a document has been loaded
		/// </summary>
		public event EventHandler<DocumentLoadedEventArgs> DocumentLoaded;

		/// <summary>
		/// Event fired when rendering is complete
		/// </summary>
		public event EventHandler<RenderCompletedEventArgs> RenderCompleted;

		/// <summary>
		/// Gets or sets get the current viewport width.
		/// </summary>
		public uint Width
		{
			get => width;
			set
			{
				if (width != value)
				{
					width = value;

					if (initialized)
					{
						UpdateViewport();
					}
				}
			}
		}

		/// <summary>
		/// Gets or sets get the current viewport height.
		/// </summary>
		public uint Height
		{
			get => height;
			set
			{
				if (height != value)
				{
					height = value;

					if (initialized)
					{
						UpdateViewport();
					}
				}
			}
		}

		/// <summary>
		/// Gets get the Blitz engine version.
		/// </summary>
		public string Version
		{
			get
			{
				IntPtr versionPtr = BlitzNative.blitz_version();

				return Marshal.PtrToStringAnsi(versionPtr)
					?? "unknown";
			}
		}

		/// <summary>
		/// Initialize the Blitz engine (must be called before creating any browsers)
		/// Safe to call multiple times - native library handles it internally.
		/// </summary>
		/// <returns></returns>
		public bool Initialize()
		{
			if (initialized)
			{
				return true;
			}

			var result = BlitzNative.blitz_init();

			if (!result)
			{
				throw new InvalidOperationException(
					"Failed to initialize Blitz engine");
			}

			context = BlitzNative.blitz_context_create(
				width,
				height);

			if (context == IntPtr.Zero)
			{
				throw new Exception(
					"Failed to create Blitz rendering context");
			}

			initialized = true;

			return initialized;
		}

		/// <summary>
		/// Load HTML content into the browser.
		/// </summary>
		/// <param name="html">HTML content string.</param>
		public void LoadHtml(
			string html)
		{
			EnsureInitialized();

			string error = string.Empty;

			var result1 = BlitzNative.blitz_load_html(
				context,
				html);

			var success1 = result1 == BlitzNative
				.BlitzResult
				.Success;

			if (!success1)
			{
				error = GetErrorMessage(result1);

				DocumentLoaded?.Invoke(
					this,
					new DocumentLoadedEventArgs
					{
						Success = success1,
						Error = error,
					});

				return;
			}

			// Wait for all external resources
			var result2 = BlitzNative.blitz_wait_for_resources(
				context,
				10);

			var success2 = result2 == BlitzNative
				.BlitzResult
				.Success;

			if (!success2)
			{
				error = "Resource loading timeout";
			}

			DocumentLoaded?.Invoke(
				this,
				new DocumentLoadedEventArgs
				{
					Success = success2,
					Error = error,
				});
		}

		public bool SupportsUrlLoading => true; // false;

		/// <summary>
		/// Load HTML from a URL (Note: currently not implemented in native library).
		/// </summary>
		/// <param name="url">URL to load.</param>
		public void LoadUrl(
			string url)
		{
			EnsureInitialized();

			string error = string.Empty;

			var result1 = BlitzNative.blitz_load_url(
				context,
				url);

			var success1 = result1 == BlitzNative
				.BlitzResult
				.Success;

			if (!success1)
			{
				error = GetErrorMessage(result1);

				DocumentLoaded?.Invoke(
					this,
					new DocumentLoadedEventArgs
					{
						Success = success1,
						Error = error,
					});

				return;
			}

			// 🔥 CRITICAL: Wait for CSS + images to load
			var result2 = BlitzNative.blitz_wait_for_resources(
				context,
				10);

			var success2 = result2 == BlitzNative
				.BlitzResult
				.Success;

			if (!success2)
			{
				error = "Resource loading timeout";
			}

			DocumentLoaded?.Invoke(
				this,
				new DocumentLoadedEventArgs
				{
					Success = success2,
					Error = error,
				});
		}

		/// <summary>
		/// Render the current document to pixel data.
		/// </summary>
		/// <param name="format">Pixel format for output.</param>
		/// <returns>Pixel data as byte array.</returns>
		public byte[] Render(
			PixelFormat format = PixelFormat.RGBA8)
		{
			EnsureInitialized();

			var nativeFormat = ConvertPixelFormat(format);

			var result = BlitzNative.blitz_render(
				context,
				nativeFormat,
				out IntPtr buffer,
				out uint size);

			byte[] pixelData = null;

			bool success = result == BlitzNative
				.BlitzResult
				.Success;

			if (success
				&& buffer != IntPtr.Zero
				&& size > 0)
			{
				pixelData = new byte[size];

				Marshal.Copy(
					buffer,
					pixelData,
					0,
					(int)size);

				BlitzNative.blitz_free_buffer(
					buffer,
					size);
			}

			RenderCompleted?.Invoke(
				this,
				new RenderCompletedEventArgs
				{
					PixelData = pixelData,
					Width = (int)width,
					Height = (int)height,
					Format = format,
					Success = success,
					Error = success
						? null
						: GetErrorMessage(result),
				});

			return pixelData;
		}

		/// <summary>
		/// Set the viewport dimensions.
		/// </summary>
		private void UpdateViewport()
		{
			if (context != IntPtr.Zero)
			{
				BlitzNative.blitz_set_viewport(
					context,
					width,
					height);
			}
		}

		// =====================
		// SCROLLING
		// =====================

		/// <summary>
		/// Set scroll position for the document.
		/// </summary>
		public void SetScroll(
			int x,
			int y)
		{
			EnsureInitialized();

			Blitz
				.BlitzNativeExtended
				.blitz_set_scroll(
					context,
					x,
					y);
		}

		/// <summary>
		/// Get document dimensions (content size, not viewport).
		/// </summary>
		public void GetDocumentSize(
			out uint width,
			out uint height)
		{
			EnsureInitialized();

			Blitz
				.BlitzNativeExtended
				.blitz_get_document_size(
					context,
					out width,
					out height);
		}

		// =====================
		// USER AGENTS
		// =====================

		/// <summary>
		/// Set user agent from preset (e.g., FirefoxLinux, SafariiOS).
		/// </summary>
		public void SetUserAgentPreset(BlitzNativeExtended.BlitzUserAgent preset)
		{
			EnsureInitialized();

			Blitz
				.BlitzNativeExtended
				.blitz_set_user_agent_preset(
					context,
					preset);
		}

		/// <summary>
		/// Set custom user agent string.
		/// </summary>
		public void SetUserAgentCustom(string userAgent)
		{
			EnsureInitialized();

			Blitz
				.BlitzNativeExtended
				.blitz_set_user_agent_custom(
					context,
					userAgent);
		}

		// =====================
		// HYPERLINKS
		// =====================

		/// <summary>
		/// Get all hyperlinks in the document.
		/// </summary>
		/// <returns></returns>
		public BlitzNativeExtended.BlitzHyperlink[] GetHyperlinks()
		{
			EnsureInitialized();

			return Blitz
				.BlitzNativeExtended
				.GetHyperlinksArray(context);
		}

		/// <summary>
		/// Find hyperlink at specific point (accounting for scroll).
		/// </summary>
		/// <returns></returns>
		public BlitzNativeExtended.BlitzHyperlink? FindHyperlinkAtPoint(
			float x,
			float y)
		{
			EnsureInitialized();

			return Blitz
				.BlitzNativeExtended
				.FindHyperlinkAtPoint(
					context,
					x,
					y);
		}

		// =====================
		// RESOURCE LOADING
		// =====================

		/// <summary>
		/// Wait for all network resources (CSS, images, fonts) to finish loading.
		/// </summary>
		public void WaitForResources(uint timeoutSeconds)
		{
			EnsureInitialized();

			BlitzNative.blitz_wait_for_resources(
				context,
				timeoutSeconds);
		}

		// =====================
		// BASE URL
		// =====================

		/// <summary>
		/// Set base URL from a file path (for resolving relative URLs).
		/// </summary>
		public void SetBaseUrlFromFile(string filePath)
		{
			EnsureInitialized();

			BlitzNative.blitz_set_base_url_from_file(
				context,
				filePath);
		}

		/// <summary>
		/// Set base URL from a full URL (for resolving relative URLs).
		/// </summary>
		public void SetBaseUrlFromUrl(string url)
		{
			EnsureInitialized();

			BlitzNative.blitz_set_base_url_from_url(
				context,
				url);
		}

		#region IDisposable

		/// <summary>
		/// Cleanup and destroy the rendering context.
		/// </summary>
		public void Dispose()
		{
			if (context != IntPtr.Zero)
			{
				BlitzNative.blitz_context_destroy(context);

				context = IntPtr.Zero;
			}

			initialized = false;
		}

		#endregion

		#endregion

		private void EnsureInitialized()
		{
			if (!initialized)
			{
				throw new InvalidOperationException(
					"Blitz engine is not initialized. Call BlitzBrowser.Initialize() before creating instances.");
			}
		}

		/// <summary>
		/// Convert managed pixel format to native format.
		/// </summary>
		private static BlitzNative.BlitzPixelFormat ConvertPixelFormat(
			PixelFormat format)
		{
			return format switch
			{
				PixelFormat.RGBA8 => BlitzNative
					.BlitzPixelFormat
					.RGBA8,
				PixelFormat.BGRA8 => BlitzNative
					.BlitzPixelFormat
					.BGRA8,
				PixelFormat.RGB8 => BlitzNative
					.BlitzPixelFormat
					.RGB8,
				_ => BlitzNative
					.BlitzPixelFormat
					.RGBA8,
			};
		}

		/// <summary>
		/// Get error message from result code.
		/// </summary>
		private static string GetErrorMessage(
			BlitzNative.BlitzResult result)
		{
			string errorTypeMessage = result switch
			{
				BlitzNative
					.BlitzResult
					.Success=> null,
				BlitzNative
					.BlitzResult
					.ErrorInvalidHandle=> "Invalid context handle",
				BlitzNative
					.BlitzResult
					.ErrorInvalidUrl=> "Invalid URL",
				BlitzNative
					.BlitzResult
					.ErrorLoadFailed=> "Failed to load document",
				BlitzNative
					.BlitzResult
					.ErrorRenderFailed=> "Rendering failed",
				BlitzNative
					.BlitzResult
					.ErrorInvalidParameter=> "Invalid parameter",
				_ => "Unknown error",
			};

			// Get the detailed error message!
			IntPtr errorPtr = BlitzNative.blitz_get_error();

			string errorMsg = Marshal.PtrToStringAnsi(
				errorPtr);

			// Example output: "Failed to fetch URL 'file:///...': Io(Os { code: 2, kind: NotFound, message: "No such file or directory" })"
			return $"Error. Type: {errorTypeMessage}; Message: {errorMsg}";
		}
	}
}
