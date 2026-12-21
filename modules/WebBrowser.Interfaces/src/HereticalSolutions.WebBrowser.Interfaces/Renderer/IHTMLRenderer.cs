using System;
using System.Runtime.InteropServices;
using HereticalSolutions.Blitz;

namespace HereticalSolutions.WebBrowser
{
	public interface IHTMLRenderer
		: IDisposable
	{
		/// <summary>
		/// Event fired when a document has been loaded
		/// </summary>
		event EventHandler<DocumentLoadedEventArgs> DocumentLoaded;

		/// <summary>
		/// Event fired when rendering is complete
		/// </summary>
		event EventHandler<RenderCompletedEventArgs> RenderCompleted;

		/// <summary>
		/// Gets or sets get the current viewport width.
		/// </summary>
		uint Width { get; set; }

		/// <summary>
		/// Gets or sets get the current viewport height.
		/// </summary>
		uint Height { get; set; }

		/// <summary>
		/// Gets get the rendering engine version.
		/// </summary>
		string Version { get; }

		/// <summary>
		/// Initialize the rendering engine (must be called before creating any browsers)
		/// Safe to call multiple times - native library handles it internally.
		/// </summary>
		/// <returns></returns>
		bool Initialize();

		/// <summary>
		/// Load HTML content into the browser.
		/// </summary>
		/// <param name="html">HTML content string.</param>
		void LoadHtml(
			string html);

		bool SupportsUrlLoading { get; }

		/// <summary>
		/// Load HTML from a URL.
		/// </summary>
		/// <param name="url">URL to load.</param>
		void LoadUrl(
			string url);

		/// <summary>
		/// Render the current document to pixel data.
		/// </summary>
		/// <param name="format">Pixel format for output.</param>
		/// <returns>Pixel data as byte array.</returns>
		byte[] Render(
			PixelFormat format = PixelFormat.RGBA8);

		// =====================
		// SCROLLING
		// =====================

		/// <summary>
		/// Set scroll position for the document.
		/// </summary>
		void SetScroll(
			int x,
			int y);

		/// <summary>
		/// Get document dimensions (content size, not viewport).
		/// </summary>
		void GetDocumentSize(
			out uint width,
			out uint height);

		// =====================
		// USER AGENTS
		// =====================

		/// <summary>
		/// Set user agent from preset (e.g., FirefoxLinux, SafariiOS).
		/// </summary>
		void SetUserAgentPreset(BlitzNativeExtended.BlitzUserAgent preset);

		/// <summary>
		/// Set custom user agent string.
		/// </summary>
		void SetUserAgentCustom(string userAgent);

		// =====================
		// HYPERLINKS
		// =====================

		/// <summary>
		/// Get all hyperlinks in the document.
		/// </summary>
		/// <returns></returns>
		BlitzNativeExtended.BlitzHyperlink[] GetHyperlinks();

		/// <summary>
		/// Find hyperlink at specific point (accounting for scroll).
		/// </summary>
		/// <returns></returns>
		BlitzNativeExtended.BlitzHyperlink? FindHyperlinkAtPoint(
			float x,
			float y);

		// =====================
		// RESOURCE LOADING
		// =====================

		/// <summary>
		/// Wait for all network resources (CSS, images, fonts) to finish loading.
		/// </summary>
		void WaitForResources(uint timeoutSeconds);

		// =====================
		// BASE URL
		// =====================

		/// <summary>
		/// Set base URL from a file path (for resolving relative URLs).
		/// </summary>
		void SetBaseUrlFromFile(string filePath);

		/// <summary>
		/// Set base URL from a full URL (for resolving relative URLs).
		/// </summary>
		void SetBaseUrlFromUrl(string url);
	}
}
