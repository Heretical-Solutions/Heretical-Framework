using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HereticalSolutions.Blitz;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Interface for web browser implementations.
	/// This abstraction prevents direct type references to native code.
	/// </summary>
	public interface IWebBrowser
		: IDisposable
	{
		bool IsInitialized { get; }

		string CurrentUrl { get; }

		uint Width { get; }

		uint Height { get; }

		uint DocumentWidth { get; }

		uint DocumentHeight { get; }

		int ScrollX { get; }

		int ScrollY { get; }

		bool CanGoBack { get; }

		bool CanGoForward { get; }

		bool Initialize();

		byte[] Render();

		void LoadHtml(string html);

		Task NavigateToUrl(string url);

		void Reload();

		void GoBack();

		void GoForward();

		void Resize(
			uint width,
			uint height);

		// =====================
		// SCROLLING
		// =====================
		void SetScroll(
			int x,
			int y);

		void ScrollBy(
			int deltaX,
			int deltaY);

		// =====================
		// HYPERLINKS
		// =====================
		BlitzNativeExtended.BlitzHyperlink[] GetHyperlinks();

		BlitzNativeExtended.BlitzHyperlink? FindHyperlinkAtPoint(
			float x,
			float y);

		// =====================
		// USER AGENT
		// =====================
		void SetUserAgent(BlitzNativeExtended.BlitzUserAgent preset);

		void SetCustomUserAgent(string userAgent);

		// =====================
		// BOOKMARKS
		// =====================
		IReadOnlyList<Bookmark> GetBookmarks();

		void AddBookmark(
			string title,
			string url);

		void RemoveBookmark(int index);

		// =====================
		// HISTORY
		// =====================
		IReadOnlyList<string> GetHistory();

		void ClearHistory();

		event EventHandler<DocumentLoadedEventArgs> PageLoaded;

		event EventHandler<RenderCompletedEventArgs> FrameRendered;

		event EventHandler<NavigationStartedEventArgs> NavigationStarted;

		event EventHandler<ErrorOccurredEventArgs> ErrorOccurred;
	}
}
