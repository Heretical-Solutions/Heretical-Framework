using System;
using System.Numerics;

using HereticalSolutions.DearImGui;
using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;

using ImGuiNET;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.WebBrowser.UI
{
	/// <summary>
	/// ImGui UI content for web browser.
	/// Displays navigation controls, address bar, and rendered page texture.
	/// </summary>
	public class BrowserContent
		: IImGuiWindowDrawable
	{
		private ImGuiIOPtr io;

		private readonly IWebBrowser browser;

		private string addressBarText = string.Empty;

		private bool addressBarFocused = false;

		private IntPtr browserTextureId = IntPtr.Zero;

		// Status
		private string statusMessage = "Ready";

		private bool isLoading = false;

		// Render callback
		public event Action RenderRequested;

		public string WindowTitle => "Blitz Web Browser";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

		private ILogger logger;

		public BrowserContent(
			IWebBrowser browser,
			ImGuiIOPtr io,
			ILogger logger)
		{
			this.browser =
				browser
				?? throw new ArgumentNullException(nameof(browser));


			// Subscribe to events
			browser.NavigationStarted += OnNavigationStarted;

			browser.PageLoaded += OnPageLoaded;

			browser.ErrorOccurred += OnError;

			addressBarText = browser.CurrentUrl;
			
			this.io = io;

			this.logger = logger;
		}

		public void SetBrowserTexture(
			IntPtr textureId)
		{
			browserTextureId = textureId;
		}

		public void Draw()
		{
			DrawNavigationBar();

			ImGui.Separator();

			DrawBrowserView();

			ImGui.Separator();

			DrawStatusBar();
		}

		public void Draw(
			EImGuiRenderMode renderMode)
		{
			Draw();
		}

		private void DrawNavigationBar()
		{
			ImGui.PushStyleVar(
				ImGuiStyleVar.FramePadding,
				new Vector2(
					8,
					6));

			// Back button
			ImGui.BeginDisabled(!browser.CanGoBack || isLoading);

			if (ImGui.Button("◀"))
			{
				browser.GoBack();
			}

			ImGui.EndDisabled();

			ImGui.SameLine();

			// Forward button
			ImGui.BeginDisabled(!browser.CanGoForward || isLoading);

			if (ImGui.Button("▶"))
			{
				browser.GoForward();
			}

			ImGui.EndDisabled();

			ImGui.SameLine();

			// Reload button
			bool canNavigate = browser.IsInitialized && !isLoading;

			ImGui.BeginDisabled(!canNavigate);

			if (ImGui.Button("⟳"))
			{
				browser.Reload();
			}

			ImGui.EndDisabled();

			ImGui.SameLine();

			// Bookmark button
			if (ImGui.Button("★"))
			{
				browser.AddBookmark(
					string.Empty,
					browser.CurrentUrl);
			}

			if (ImGui.IsItemHovered())
			{
				ImGui.SetTooltip("Bookmark this page");
			}

			ImGui.SameLine();

			// Address bar
			ImGui.SetNextItemWidth(-80);

			if (ImGui.InputText(
				"##addressbar",
				ref addressBarText,
				1024,
				ImGuiInputTextFlags.EnterReturnsTrue))
			{
				NavigateToUrl(addressBarText);
			}

			if (ImGui.IsItemActivated())
			{
				addressBarFocused = true;
			}

			if (ImGui.IsItemDeactivated())
			{
				addressBarFocused = false;
			}

			ImGui.SameLine();

			if (ImGui.Button("Go") || (addressBarFocused && ImGui.IsKeyPressed(ImGuiKey.Enter)))
			{
				NavigateToUrl(addressBarText);
			}

			ImGui.PopStyleVar();

			// Display info
			ImGui.Text($"Viewport: {browser.Width}x{browser.Height}");

			ImGui.SameLine();

			ImGui.Text($" | Document: {browser.DocumentWidth}x{browser.DocumentHeight}");

			ImGui.SameLine();

			ImGui.Text($" | Scroll: {browser.ScrollY}/{browser.DocumentHeight - browser.Height}");
		}

		private void DrawBrowserView()
		{
			Vector2 availSize = ImGui.GetContentRegionAvail();

			if (browserTextureId != IntPtr.Zero)
			{
				// Calculate aspect-fit sizing
				float browserAspect = (float)browser.Width / browser.Height;

				float availAspect = availSize.X / availSize.Y;

				Vector2 imageSize;

				if (browserAspect > availAspect)
				{
					// Wider - fit to width
					imageSize = new Vector2(
						availSize.X,
						availSize.X / browserAspect);
				}
				else
				{
					// Taller - fit to height
					imageSize = new Vector2(
						availSize.Y * browserAspect,
						availSize.Y);
				}

				// Center the image
				Vector2 cursorPos = ImGui.GetCursorPos();

				Vector2 offset = new Vector2(
					(availSize.X - imageSize.X) * 0.5f,
					(availSize.Y - imageSize.Y) * 0.5f);

				ImGui.SetCursorPos(new Vector2(
					cursorPos.X + offset.X,
					cursorPos.Y + offset.Y));

				Vector2 imagePos = ImGui.GetCursorScreenPos();

				// Draw browser texture
				ImGui.Image(
					browserTextureId,
					imageSize);

				// Check for mouse scroll
				if (ImGui.IsItemHovered())
				{
					float mouseWheel = io
						.MouseWheel;

					if (mouseWheel != 0)
					{
						// Mouse wheel: positive = scroll up, negative = scroll downG
						int scrollDelta = -1 * (int)(mouseWheel * 50);

						// Scroll 50 pixels per scroll notch
						browser.ScrollBy(
							0,
							scrollDelta);

						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log($"Scroll detected: {mouseWheel} → delta: {scrollDelta}, new scroll: {browser.ScrollY}");

						// Request re-render
						RenderRequested?.Invoke();
					}
				}

				// Check for hyperlink hover and click
				if (ImGui.IsItemHovered())
				{
					Vector2 mousePos = ImGui.GetMousePos();

					// Convert mouse position to browser coordinates
					Vector2 relativeMouse = new Vector2(
						mousePos.X - imagePos.X,
						mousePos.Y - imagePos.Y);

					// Scale to browser resolution
					float scaleX = browser.Width / imageSize.X;

					float scaleY = browser.Height / imageSize.Y;

					float browserX = relativeMouse.X * scaleX;

					float browserY = relativeMouse.Y * scaleY;

					// Find hyperlink at this position
					var hoveredLink = browser.FindHyperlinkAtPoint(
						browserX,
						browserY);

					if (hoveredLink.HasValue)
					{
						// Change cursor to hand
						ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

						// Show tooltip with URL
						string href = hoveredLink
							.Value
							.GetHref();

						string title = hoveredLink
							.Value
							.GetTitle();

						if (!string.IsNullOrEmpty(title))
						{
							ImGui.SetTooltip($"{title}\n{href}");
						}
						else
						{
							ImGui.SetTooltip(href);
						}

						// Handle click
						if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
						{
							// Resolve relative URL against current page URL
							string resolvedUrl = ResolveUrl(
								href,
								browser.CurrentUrl);

							logger
								.Prepare(
									GetType(),
									ESeverity.VERBOSE)
								.Log($"Navigating from '{browser.CurrentUrl}' to '{href}' → resolved: '{resolvedUrl}'");

							NavigateToUrl(resolvedUrl);
						}
					}
				}

				// Draw scrollbar indicator if page is scrollable
				DrawScrollIndicator(
					imageSize,
					imagePos);
			}
			else
			{
				// No texture - show placeholder
				Vector2 textSize = ImGui.CalcTextSize("Browser texture not available");

				Vector2 centerPos = new Vector2(
					(availSize.X - textSize.X) * 0.5f,
					(availSize.Y - textSize.Y) * 0.5f);

				ImGui.SetCursorPos(centerPos);

				ImGui.TextDisabled("Browser texture not available");
			}
		}

		private void DrawScrollIndicator(
			Vector2 imageSize,
			Vector2 imagePos)
		{
			int maxScroll = (int)browser.DocumentHeight - (int)browser.Height;

			if (maxScroll <= 0)
			{
				return; // No scrolling needed
			}

			// Scrollbar dimensions
			float scrollbarWidth = 12f;

			float scrollbarHeight = imageSize.Y;

			// Calculate thumb height and position
			float viewportRatio = (float)browser.Height / browser.DocumentHeight;

			float thumbHeight = scrollbarHeight * viewportRatio;

			thumbHeight = System.Math.Max(
				thumbHeight,
				30f); // Min 30px

			float scrollRatio = (float)browser.ScrollY / maxScroll;

			float thumbY = scrollRatio * (scrollbarHeight - thumbHeight);

			// Draw scrollbar track
			Vector2 trackStart = new Vector2(
				imagePos.X + imageSize.X - scrollbarWidth - 2,
				imagePos.Y);

			Vector2 trackEnd = new Vector2(
				trackStart.X + scrollbarWidth,
				trackStart.Y + scrollbarHeight);

			ImGui
				.GetWindowDrawList()
				.AddRectFilled(
					trackStart,
					trackEnd,
					ImGui.GetColorU32(new Vector4(
						0.2f,
						0.2f,
						0.2f,
						0.7f)));

			// Draw scrollbar thumb
			Vector2 thumbStart = new Vector2(
				trackStart.X,
				trackStart.Y + thumbY);

			Vector2 thumbEnd = new Vector2(
				thumbStart.X + scrollbarWidth,
				thumbStart.Y + thumbHeight);

			bool isHovered = ImGui.IsMouseHoveringRect(
				thumbStart,
				thumbEnd);

			uint thumbColor = isHovered
				? ImGui.GetColorU32(new Vector4(
					0.8f,
					0.8f,
					0.8f,
					1.0f))
				: ImGui.GetColorU32(new Vector4(
					0.6f,
					0.6f,
					0.6f,
					0.9f));

			ImGui
				.GetWindowDrawList()
				.AddRectFilled(
					thumbStart,
					thumbEnd,
					thumbColor,
					3f); // Rounded corners

			// Handle scrollbar interaction
			if (ImGui.IsMouseHoveringRect(
				trackStart,
				trackEnd))
			{
				// Click on track to jump
				if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
				{
					Vector2 mousePos = ImGui.GetMousePos();

					float clickY = mousePos.Y - trackStart.Y;

					// Jump to clicked position
					float clickRatio = clickY / scrollbarHeight;

					int newScroll = (int)(clickRatio * maxScroll);

					browser.SetScroll(
						0,
						newScroll);

					RenderRequested?.Invoke();
				}

				// Drag thumb
				if (ImGui.IsMouseDragging(ImGuiMouseButton.Left) && isHovered)
				{
					Vector2 dragDelta = ImGui.GetMouseDragDelta(ImGuiMouseButton.Left);

					ImGui.ResetMouseDragDelta(ImGuiMouseButton.Left);

					// Convert drag pixels to scroll amount
					float dragRatio = dragDelta.Y / (scrollbarHeight - thumbHeight);

					int scrollDelta = (int)(dragRatio * maxScroll);

					browser.ScrollBy(
						0,
						scrollDelta);

					RenderRequested?.Invoke();
				}
			}
		}

		private string ResolveUrl(
			string href,
			string baseUrl)
		{
			// If href is already absolute, return as-is
			if (href.StartsWith("http://") || href.StartsWith("https://") || href.StartsWith("file://"))
			{
				return href;
			}

			// If no base URL, can't resolve
			if (string.IsNullOrEmpty(baseUrl))
			{
				return href;
			}

			try
			{
				// Use Uri to resolve relative URLs properly
				Uri baseUri = new Uri(baseUrl);

				Uri resolvedUri = new Uri(
					baseUri,
					href);

				return resolvedUri.ToString();
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning($"Failed to resolve URL '{href}' against base '{baseUrl}': {ex.Message}");

				return href;
			}
		}

		private void DrawStatusBar()
		{
			ImGui.Text("Status:");

			ImGui.SameLine();

			if (isLoading)
			{
				ImGui.TextColored(
					new Vector4(
						1,
						1,
						0,
						1),
					"Loading...");
			}
			else
			{
				ImGui.TextColored(
					new Vector4(
						0,
						1,
						0,
						1),
					statusMessage);
			}

			ImGui.SameLine(ImGui.GetWindowWidth() - 200);

			ImGui.Text($"URL: {browser.CurrentUrl}");
		}

		private void NavigateToUrl(string url)
		{
			if (string.IsNullOrWhiteSpace(url))
			{
				return;
			}

			isLoading = true;

			statusMessage = $"Loading {url}...";

			// Add http:// if missing
			if (!url.StartsWith("http://") && !url.StartsWith("https://") &&
				!url.StartsWith("about:") && !url.StartsWith("file://"))
			{
				url = "https://" + url;
			}

			// Fire and forget - async navigation happens in background
			_ = browser.NavigateToUrl(url);
		}

		private void OnNavigationStarted(
			object sender,
			NavigationStartedEventArgs e)
		{
			isLoading = true;

			statusMessage = $"Navigating to {e.Url}...";

			addressBarText = e.Url;
		}

		private void OnPageLoaded(
			object sender,
			object e)
		{
			isLoading = false;

			statusMessage = "Page loaded successfully";

			addressBarText = browser.CurrentUrl;
		}

		private void OnError(
			object sender,
			ErrorOccurredEventArgs e)
		{
			isLoading = false;

			statusMessage = $"Error: {e.Error}";
		}
	}
}
