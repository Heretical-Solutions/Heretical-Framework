using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HereticalSolutions.Blitz;
using HereticalSolutions.Logging;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Web browser implementation using html rendering engine.
	/// Provides off-screen HTML rendering with texture output.
	/// </summary>
	public class WebBrowser
		: IWebBrowser
	{
		private const string FALLBACKURL = "about:blank";

		private readonly IHTMLRenderer renderer;

		private readonly ILogger logger;

		private bool initialized = false;

		private string currentUrl = FALLBACKURL;

		private byte[] lastRenderedFrame;

		// History and navigation
		private readonly List<string> history = new List<string>();

		private int historyIndex = -1;

		// Bookmarks
		private readonly List<Bookmark> bookmarks = new List<Bookmark>();

		// Scrolling
		private int scrollX = 0;

		private int scrollY = 0;

		private uint documentWidth = 0;

		private uint documentHeight = 0;

		// User agent
		private BlitzNativeExtended.BlitzUserAgent currentUserAgent = BlitzNativeExtended
			.BlitzUserAgent
			.FirefoxLinux;

		public WebBrowser(
			IHTMLRenderer renderer,
			ILogger logger)
		{
			this.logger = logger;

			this.renderer = renderer
				?? throw new ArgumentNullException(nameof(renderer));
		}

		#region IWebBrowser

		public bool IsInitialized => initialized;

		public string CurrentUrl => currentUrl;

		public uint Width => renderer.Width;

		public uint Height => renderer.Height;

		public uint DocumentWidth => documentWidth;

		public uint DocumentHeight => documentHeight;

		public int ScrollX => scrollX;

		public int ScrollY => scrollY;

		public bool CanGoBack => historyIndex > 0;

		public bool CanGoForward => historyIndex < history.Count - 1;

		/// <summary>
		/// Initialize the browser.
		/// </summary>
		/// <returns></returns>
		public bool Initialize()
		{
			if (initialized)
			{
				return true;
			}

			try
			{
				if (!renderer.Initialize())
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError(
							"Failed to initialize renderer");

					return false;
				}

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						$"Initialized renderer (version: {renderer.Version})");

				// Subscribe to browser events
				renderer.DocumentLoaded += OnDocumentLoaded;

				renderer.RenderCompleted += OnRenderCompleted;

				// Set default user agent
				renderer.SetUserAgentPreset(currentUserAgent);

				initialized = true;

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						"Browser initialized successfully");

				// Load default page
				LoadDefaultPage();

				return true;
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Failed to initialize browser: {ex.Message}");

				ErrorOccurred?.Invoke(
					this,
					new ErrorOccurredEventArgs
					{
						Error = $"Initialization failed: {ex.Message}",
					});

				return false;
			}
		}

		/// <summary>
		/// Render current page and get pixel data.
		/// </summary>
		/// <returns></returns>
		public byte[] Render()
		{
			if (!initialized)
			{
				return null;
			}

			try
			{
				lastRenderedFrame = renderer.Render(PixelFormat.RGBA8);

				// Update document size after rendering (needed for scroll calculations)
				renderer.GetDocumentSize(
					out uint newDocWidth,
					out uint newDocHeight);

				if (newDocWidth != documentWidth
					|| newDocHeight != documentHeight)
				{
					documentWidth = newDocWidth;

					documentHeight = newDocHeight;

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"Document size updated: {documentWidth}x{documentHeight}");
				}

				return lastRenderedFrame;
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Render failed: {ex.Message}");

				ErrorOccurred?.Invoke(
					this,
					new ErrorOccurredEventArgs
					{
						Error = $"Render failed: {ex.Message}",
					});

				return null;
			}
		}

		/// <summary>
		/// Load HTML content directly.
		/// </summary>
		public void LoadHtml(
			string html)
		{
			if (!initialized)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						"Browser not initialized");

				return;
			}

			try
			{
				currentUrl = FALLBACKURL;

				renderer.LoadHtml(html);
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Failed to load HTML: {ex.Message}");

				ErrorOccurred?.Invoke(
					this,
					new ErrorOccurredEventArgs
					{
						Error = $"Failed to load HTML: {ex.Message}",
					});
			}
		}

		/// <summary>
		/// Navigate to a URL.
		/// </summary>
		/// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
		public async Task NavigateToUrl(
			string url)
		{
			if (!initialized)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						"Browser not initialized");

				return;
			}

			if (string.IsNullOrWhiteSpace(url))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						"Invalid URL");

				return;
			}

			try
			{
				// Add to history (remove forward history if navigating from middle)
				if (historyIndex < history.Count - 1)
				{
					history.RemoveRange(
						historyIndex + 1,
						history.Count - historyIndex - 1);
				}

				history.Add(url);

				historyIndex = history.Count - 1;

				currentUrl = url;

				// Reset scroll position
				scrollX = 0;

				scrollY = 0;

				if (initialized)
				{
					renderer.SetScroll(
						0,
						0);
				}

				NavigationStarted?.Invoke(
					this,
					new NavigationStartedEventArgs
					{
						Url = url,
					});

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						$"Navigating to: {url}");

				if (renderer.SupportsUrlLoading)
				{
					renderer.LoadUrl(url);
				}
				else
				{
					string html;

					// Set base URL FIRST so relative URLs work correctly
					if (url.StartsWith(
						"file://",
						StringComparison.OrdinalIgnoreCase))
					{
						// For file:// URLs, use blitz_set_base_url_from_file
						Uri fileUri = new Uri(url);

						string localPath = fileUri.LocalPath;

						renderer.SetBaseUrlFromFile(localPath);

						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log($"Set base URL from file: {localPath}");
					}
					else
					{
						// For http:// URLs, use blitz_set_base_url_from_url
						renderer.SetBaseUrlFromUrl(url);

						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log($"Set base URL from URL: {url}");
					}

					// Check if it's a file:// URL
					if (url.StartsWith(
						"file://",
						StringComparison.OrdinalIgnoreCase))
					{
						// Convert file:// URL to local path
						Uri fileUri = new Uri(url);

						string localPath = fileUri.LocalPath;

						logger
							.Prepare(
								GetType(),
								ESeverity.INFO)
							.Log(
								$"Reading local file: {localPath}");

						html = await Task.Run(
							() =>
								File.ReadAllText(
								localPath));
					}
					else
					{
						logger
							.Prepare(
								GetType(),
								ESeverity.INFO)
							.Log(
								$"Fetching HTML from: {url}");

						var client = new HttpClient
						{
							Timeout = TimeSpan.FromSeconds(30),
						};

						html = await client.GetStringAsync(
							url);

						logger
							.Prepare(
								GetType(),
								ESeverity.INFO)
							.Log(
								$"Received {html.Length} bytes of HTML");
					}

					// Inline CSS stylesheets to fix relative URL issues in CSS files
					logger
						.Prepare(
							GetType(),
							ESeverity.INFO)
						.Log(
							"Inlining CSS stylesheets");

					html = await InlineCssStylesheets(
						html,
						url);

					// Convert remaining relative URLs to absolute to prevent Blitz panics
					html = MakeUrlsAbsolute(
						html,
						url);

					logger
						.Prepare(
							GetType(),
							ESeverity.INFO)
						.Log(
							$"Loading HTML into renderer");

					renderer.LoadHtml(html);

					// Wait for resources to load (CSS, images, fonts)
					renderer.WaitForResources(10); // 10 second timeout

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"HTML loaded successfully");
				}
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Navigation failed: {ex.Message}");

				ErrorOccurred?.Invoke(
					this,
					new ErrorOccurredEventArgs
					{
						Error = $"Navigation failed: {ex.Message}",
					});
			}
		}

		/// <summary>
		/// Reload current page.
		/// </summary>
		public void Reload()
		{
			if (!initialized)
			{
				return;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log(
					"Reloading page");

			// Fire and forget
			_ = NavigateToUrl(currentUrl);
		}

		/// <summary>
		/// Navigate back in history.
		/// </summary>
		public void GoBack()
		{
			if (!CanGoBack)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log("Cannot go back - at beginning of history");

				return;
			}

			historyIndex--;

			string url = history[historyIndex];

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Going back to: {url}");

			// Navigate without adding to history
			_ = NavigateToUrlWithoutHistory(url);
		}

		/// <summary>
		/// Navigate forward in history.
		/// </summary>
		public void GoForward()
		{
			if (!CanGoForward)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log("Cannot go forward - at end of history");

				return;
			}

			historyIndex++;

			string url = history[historyIndex];

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Going forward to: {url}");

			// Navigate without adding to history
			_ = NavigateToUrlWithoutHistory(url);
		}

		/// <summary>
		/// Navigate to URL without modifying history (used by GoBack/GoForward).
		/// </summary>
		private async Task NavigateToUrlWithoutHistory(string url)
		{
			if (!initialized)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("Browser not initialized");

				return;
			}

			currentUrl = url;

			// Reset scroll position
			scrollX = 0;

			scrollY = 0;

			if (initialized)
			{
				renderer.SetScroll(
					0,
					0);
			}

			NavigationStarted?.Invoke(
				this,
				new NavigationStartedEventArgs { Url = url });

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Navigating to: {url}");

			try
			{
				if (renderer.SupportsUrlLoading)
				{
					renderer.LoadUrl(url);
				}
				else
				{
					string html;

					if (url.StartsWith(
						"file://",
						StringComparison.OrdinalIgnoreCase))
					{
						Uri fileUri = new Uri(url);

						string localPath = fileUri.LocalPath;

						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log($"Reading local file: {localPath}");

						html = await Task.Run(() =>
							File.ReadAllText(localPath));
					}
					else
					{
						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log($"Fetching HTML from: {url}");

						var client = new HttpClient
						{
							Timeout = TimeSpan.FromSeconds(30),
						};

						html = await client.GetStringAsync(url);

						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log($"Received {html.Length} bytes of HTML");
					}

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log("Inlining CSS stylesheets");

					html = await InlineCssStylesheets(
						html,
						url);

					html = MakeUrlsAbsolute(
						html,
						url);

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"Loading HTML into renderer");

					renderer.LoadHtml(html);

					renderer.WaitForResources(10);

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"HTML loaded successfully");
				}
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Navigation failed: {ex.Message}");

				ErrorOccurred?.Invoke(
					this,
					new ErrorOccurredEventArgs { Error = $"Navigation failed: {ex.Message}" });
			}
		}

		/// <summary>
		/// Resize browser viewport.
		/// </summary>
		public void Resize(
			uint width,
			uint height)
		{
			if (Width == width
				&& Height == height)
			{
				return;
			}

			if (initialized
				&& renderer != null)
			{
				renderer.Width = width;

				renderer.Height = height;

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						$"Browser resized to {width}x{height}");
			}
		}

		// Events
		public event EventHandler<DocumentLoadedEventArgs> PageLoaded;

		public event EventHandler<RenderCompletedEventArgs> FrameRendered;

		public event EventHandler<NavigationStartedEventArgs> NavigationStarted;

		public event EventHandler<ErrorOccurredEventArgs> ErrorOccurred;

		public void Dispose()
		{
			if (!initialized)
			{
				return;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log(
					"Disposing web browser");

			if (renderer != null)
			{
				renderer.DocumentLoaded -= OnDocumentLoaded;

				renderer.RenderCompleted -= OnRenderCompleted;

				renderer.Dispose();
			}

			lastRenderedFrame = null;

			initialized = false;
		}

		#endregion

		/// <summary>
		/// Get last rendered frame without re-rendering.
		/// </summary>
		/// <returns></returns>
		public byte[] GetLastFrame()
		{
			return lastRenderedFrame;
		}

		private void OnDocumentLoaded(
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
						"Document loaded successfully");
			}
			else
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Document load failed: {e.Error}");
			}

			PageLoaded?.Invoke(
				this,
				e);
		}

		private void OnRenderCompleted(
			object sender,
			RenderCompletedEventArgs e)
		{
			if (e.Success)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log(
						$"Frame rendered: {e.Width}x{e.Height}, {e.PixelData?.Length ?? 0} bytes");
			}
			else
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Render completed with error: {e.Error}");
			}

			FrameRendered?.Invoke(
				this,
				e);
		}

		private void LoadDefaultPage()
		{
			// Load a real web page by default
			// Fire and forget
			_ = NavigateToUrl("https://motherfuckingwebsite.com");
		}

		/// <summary>
		/// Inline CSS stylesheets to fix relative URL issues inside CSS files.
		/// </summary>
		private async Task<string> InlineCssStylesheets(
			string html,
			string baseUrl)
		{
			Uri baseUri = new Uri(baseUrl);

			// Find all <link rel="stylesheet" href="..."> tags
			var cssLinkPattern = @"<link\s+[^>]*?rel\s*=\s*[""']stylesheet[""'][^>]*?href\s*=\s*[""']([^""']+)[""'][^>]*?/?>";

			var matches = Regex.Matches(
				html,
				cssLinkPattern,
				RegexOptions.IgnoreCase);

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Found {matches.Count} CSS stylesheets to inline");

			foreach (Match match in matches)
			{
				string cssUrl = match.Groups[1]
					.Value;

				// Skip data: and other non-fetchable URLs
				if (cssUrl.StartsWith(
					"data:",
					StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				try
				{
					// Resolve CSS URL relative to base
					Uri cssUri = new Uri(
						baseUri,
						cssUrl);

					string absoluteCssUrl = cssUri.AbsoluteUri;

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"Fetching CSS: {absoluteCssUrl}");

					// Fetch CSS content
					string cssContent;

					if (absoluteCssUrl.StartsWith(
						"file://",
						StringComparison.OrdinalIgnoreCase))
					{
						string localPath = cssUri.LocalPath;

						cssContent = await Task.Run(() =>
							File.ReadAllText(localPath));
					}
					else
					{
						var client = new HttpClient();

						cssContent = await client.GetStringAsync(absoluteCssUrl);
					}

					// Convert relative URLs inside CSS to absolute
					cssContent = ConvertCssUrls(
						cssContent,
						absoluteCssUrl);

					// Replace <link> tag with <style> tag
					string styleTag = $"<style>/* Inlined from {cssUrl} */\n{cssContent}\n</style>";

					html = html.Replace(
						match.Value,
						styleTag);

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"Inlined CSS from {cssUrl}");
				}
				catch (Exception ex)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"Failed to inline CSS from {cssUrl}: {ex.Message}");
				}
			}

			return html;
		}

		/// <summary>
		/// Convert all url() references in CSS to absolute URLs.
		/// </summary>
		private string ConvertCssUrls(
			string css,
			string cssFileUrl)
		{
			Uri cssUri = new Uri(cssFileUrl);

			return Regex.Replace(
				css,
				@"url\s*\(\s*[""']?([^)""']+)[""']?\s*\)",
				match =>
					{
					string url = match.Groups[1]
						.Value
						.Trim();

					// Skip already absolute URLs
					if (url.StartsWith(
						"http://",
						StringComparison.OrdinalIgnoreCase)
						|| url.StartsWith(
							"https://",
							StringComparison.OrdinalIgnoreCase)
						|| url.StartsWith(
							"data:",
							StringComparison.OrdinalIgnoreCase)
						|| url.StartsWith(
							"blob:",
							StringComparison.OrdinalIgnoreCase))
					{
						return match.Value;
					}

					// Protocol-relative URLs
					if (url.StartsWith(
						"//",
						StringComparison.Ordinal))
					{
						string scheme = (cssUri.Scheme == "file")
							? "https"
							: cssUri.Scheme;

						return $"url({scheme}:{url})";
					}

					// Relative URLs - resolve against CSS file location
					try
					{
						Uri absoluteUri = new Uri(
							cssUri,
							url);

						return $"url({absoluteUri.AbsoluteUri})";
					}
					catch
					{
						return match.Value; // Keep original if resolution fails
					}
				},
				RegexOptions.IgnoreCase);
		}

		/// <summary>
		/// Convert all relative URLs in HTML to absolute URLs to prevent Blitz panics with CSS contexts.
		/// </summary>
		private string MakeUrlsAbsolute(
			string html,
			string baseUrl)
		{
			Uri baseUri = new Uri(baseUrl);

			// Helper to check if URL is already absolute (don't convert these)
			bool IsAbsoluteUrl(string url)
			{
				return url.StartsWith(
					"http://",
					StringComparison.OrdinalIgnoreCase)
					|| url.StartsWith(
						"https://",
						StringComparison.OrdinalIgnoreCase)
					|| url.StartsWith(
						"data:",
						StringComparison.OrdinalIgnoreCase)
					|| url.StartsWith(
						"blob:",
						StringComparison.OrdinalIgnoreCase);

				// Note: // (protocol-relative) is NOT absolute, needs scheme resolution
			}

			// Helper to resolve protocol-relative URLs
			string ResolveUrl(string url)
			{
				// Protocol-relative URLs: //cdn.com/file.js
				if (url.StartsWith(
					"//",
					StringComparison.Ordinal))
				{
					// Use base scheme, but default to https if it's file://
					string scheme = (baseUri.Scheme == "file")
						? "https"
						: baseUri.Scheme;

					return scheme + ":" + url;
				}

				// Regular relative URLs
				return new Uri(
					baseUri,
					url).AbsoluteUri;
			}

			// 1. Convert URLs in src attributes (img, script, iframe, etc.)
			html = Regex.Replace(
				html,
				@"(<(?:img|script|iframe|embed|source|track|audio|video)[^>]*?\ssrc\s*=\s*[""'])([^""']+)([""'])",
				match =>
					{
					string url = match.Groups[2]
						.Value;

					if (IsAbsoluteUrl(url))
					{
						return match.Value;
					}

					return match.Groups[1]
						.Value + ResolveUrl(url) + match.Groups[3]
							.Value;
				},
				RegexOptions.IgnoreCase);

			// 2. Convert URLs in href attributes (a, link, etc.)
			html = Regex.Replace(
				html,
				@"(<(?:a|link|area|base)[^>]*?\shref\s*=\s*[""'])([^""'#]+)([""'])",
				match =>
					{
					string url = match.Groups[2]
						.Value;

					if (IsAbsoluteUrl(url))
					{
						return match.Value;
					}

					return match.Groups[1]
						.Value + ResolveUrl(url) + match.Groups[3]
							.Value;
				},
				RegexOptions.IgnoreCase);

			// 3. Convert url() in CSS (most important for the panic fix)
			html = Regex.Replace(
				html,
				@"url\s*\(\s*[""']?([^)""']+)[""']?\s*\)",
				match =>
					{
					string url = match.Groups[1]
						.Value
						.Trim();

					if (IsAbsoluteUrl(url))
					{
						return match.Value;
					}

					return $"url({ResolveUrl(url)})";
				},
				RegexOptions.IgnoreCase);

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Converted relative URLs to absolute for: {baseUrl}");

			return html;
		}

		// =====================
		// SCROLLING
		// =====================
		public void SetScroll(
			int x,
			int y)
		{
			if (!initialized)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("Browser not initialized");

				return;
			}

			int maxScrollX = Math.Max(
				0,
				(int)documentWidth - (int)Width);

			int maxScrollY = Math.Max(
				0,
				(int)documentHeight - (int)Height);

			scrollX = Math.Max(
				0,
				Math.Min(
					x,
					maxScrollX));

			scrollY = Math.Max(
				0,
				Math.Min(
					y,
					maxScrollY));

			renderer.SetScroll(
				scrollX,
				scrollY);

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Scroll set to: {scrollX}, {scrollY} (max: {maxScrollX}, {maxScrollY}, doc: {documentWidth}x{documentHeight}, viewport: {Width}x{Height})");
		}

		public void ScrollBy(
			int deltaX,
			int deltaY)
		{
			SetScroll(
				scrollX + deltaX,
				scrollY + deltaY);
		}

		// =====================
		// HYPERLINKS
		// =====================
		public BlitzNativeExtended.BlitzHyperlink[] GetHyperlinks()
		{
			if (!initialized)
			{
				return Array.Empty<BlitzNativeExtended.BlitzHyperlink>();
			}

			return renderer.GetHyperlinks();
		}

		public BlitzNativeExtended.BlitzHyperlink? FindHyperlinkAtPoint(
			float x,
			float y)
		{
			if (!initialized)
			{
				return null;
			}

			// Hyperlinks from Blitz are in viewport coordinates (0,0 = top-left of visible area)
			// No scroll adjustment needed - they're already relative to what's rendered
			return renderer.FindHyperlinkAtPoint(
				x,
				y);
		}

		// =====================
		// USER AGENT
		// =====================
		public void SetUserAgent(BlitzNativeExtended.BlitzUserAgent preset)
		{
			currentUserAgent = preset;

			if (initialized)
			{
				renderer.SetUserAgentPreset(preset);

				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"User agent set to: {preset}");
			}
		}

		public void SetCustomUserAgent(string userAgent)
		{
			if (initialized)
			{
				renderer.SetUserAgentCustom(userAgent);

				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Custom user agent set: {userAgent}");
			}
		}

		// =====================
		// BOOKMARKS
		// =====================
		public IReadOnlyList<Bookmark> GetBookmarks()
		{
			return bookmarks.AsReadOnly();
		}

		public void AddBookmark(
			string title,
			string url)
		{
			if (string.IsNullOrWhiteSpace(url))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("Cannot bookmark empty URL");

				return;
			}

			// Check if already bookmarked
			if (bookmarks.Any(b =>
				b.Url == url))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"URL already bookmarked: {url}");

				return;
			}

			bookmarks.Add(new Bookmark(
				title ?? url,
				url));

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Bookmark added: {title} - {url}");
		}

		public void RemoveBookmark(int index)
		{
			if (index < 0
				|| index >= bookmarks.Count)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Invalid bookmark index: {index}");

				return;
			}

			var bookmark = bookmarks[index];

			bookmarks.RemoveAt(index);

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Bookmark removed: {bookmark.Title}");
		}

		// =====================
		// HISTORY
		// =====================
		public IReadOnlyList<string> GetHistory()
		{
			return history.AsReadOnly();
		}

		public void ClearHistory()
		{
			history.Clear();

			historyIndex = -1;

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log("History cleared");
		}
	}
}
