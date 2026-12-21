using System;
using System.Linq;

using HereticalSolutions.Blitz;
using HereticalSolutions.WebBrowser;

using NUnit.Framework;

namespace HereticalSolutions.WebBrowser.Tests
{
	[TestFixture]
	public sealed class WebBrowserNavigationTests
	{
		private const string DefaultPageUrl = "https://motherfuckingwebsite.com";

		private RecordingLogger logger;

		private StubRenderer renderer;

		private WebBrowser browser;

		[SetUp]
		public void SetUp()
		{
			logger = new RecordingLogger();

			renderer = new StubRenderer();

			browser = new WebBrowser(
				renderer,
				logger);

			Assert.True(browser.Initialize());
		}

		[Test]
		public void NavigateToUrl_BeforeInitialize_DoesNotNavigate()
		{
			WebBrowser cold = new WebBrowser(
				renderer,
				logger);

			cold.NavigateToUrl("https://example.com");

			CollectionAssert.DoesNotContain(
				"https://example.com",
				renderer.LoadedUrlCalls);
			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Browser not initialized")));
		}

		[Test]
		public void NavigateToUrl_InvalidUrl_NoHistoryChange()
		{
			browser.NavigateToUrl("   ");

			CollectionAssert.AreEqual(
				new[] { DefaultPageUrl },
				browser.GetHistory());
			Assert.AreEqual(DefaultPageUrl, browser.CurrentUrl);
			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Invalid URL")));
		}

		[Test]
		public void NavigateToUrl_AppendsHistoryAndAdvancesCurrentUrl()
		{
			browser.NavigateToUrl("https://a.example");
			browser.NavigateToUrl("https://b.example");

			CollectionAssert.AreEqual(
				new[] { DefaultPageUrl, "https://a.example", "https://b.example" },
				browser.GetHistory());
			Assert.AreEqual("https://b.example", browser.CurrentUrl);
			Assert.True(browser.CanGoBack);
			Assert.False(browser.CanGoForward);
		}

		[Test]
		public void NavigateToUrl_MidHistoryNavigation_TruncatesForwardHistory()
		{
			browser.NavigateToUrl("https://a.example");
			browser.NavigateToUrl("https://b.example");

			browser.GoBack();
			Assert.AreEqual("https://a.example", browser.CurrentUrl);

			browser.NavigateToUrl("https://c.example");

			CollectionAssert.AreEqual(
				new[] { DefaultPageUrl, "https://a.example", "https://c.example" },
				browser.GetHistory());
			Assert.False(browser.CanGoForward);
		}

		[Test]
		public void NavigateToUrl_ResetsScrollPosition()
		{
			renderer.DocumentWidth = 2000;
			renderer.DocumentHeight = 3000;
			browser.Render();

			browser.SetScroll(100, 100);
			Assert.AreEqual(100, browser.ScrollX);

			browser.NavigateToUrl("https://a.example");

			Assert.AreEqual(0, browser.ScrollX);
			Assert.AreEqual(0, browser.ScrollY);
			CollectionAssert.Contains(
				renderer.ScrollCalls,
				(0, 0));
		}

		[Test]
		public void Reload_ReNavigatesCurrentUrl()
		{
			browser.NavigateToUrl("https://a.example");

			browser.Reload();

			var history = browser.GetHistory();
			Assert.AreEqual("https://a.example", history[history.Count - 1]);
			Assert.AreEqual(3, history.Count);
		}

		[Test]
		public void GoBack_GoForward_TraverseHistoryWithoutAddingEntries()
		{
			browser.NavigateToUrl("https://a.example");
			browser.NavigateToUrl("https://b.example");

			browser.GoBack();
			Assert.AreEqual("https://a.example", browser.CurrentUrl);
			Assert.True(browser.CanGoBack);
			Assert.True(browser.CanGoForward);

			browser.GoBack();
			Assert.AreEqual(DefaultPageUrl, browser.CurrentUrl);
			Assert.False(browser.CanGoBack);

			browser.GoForward();
			Assert.AreEqual("https://a.example", browser.CurrentUrl);

			browser.GoForward();
			Assert.AreEqual("https://b.example", browser.CurrentUrl);
			Assert.False(browser.CanGoForward);

			CollectionAssert.AreEqual(
				new[] { DefaultPageUrl, "https://a.example", "https://b.example" },
				browser.GetHistory());
		}

		[Test]
		public void Resize_SameSize_DoesNotTouchRenderer()
		{
			browser.Resize(800, 600);

			Assert.IsEmpty(renderer.ViewportAssignments);
			Assert.AreEqual(800u, renderer.Width);
			Assert.AreEqual(600u, renderer.Height);
		}

		[Test]
		public void Resize_DifferentSize_UpdatesRenderer()
		{
			browser.Resize(1024, 768);

			Assert.AreEqual(1024u, browser.Width);
			Assert.AreEqual(768u, browser.Height);
			CollectionAssert.AreEqual(
				new uint[] { 1024u, 768u },
				renderer.ViewportAssignments);
		}

		[Test]
		public void SetScroll_ClampsToDocumentBounds()
		{
			renderer.DocumentWidth = 2000;
			renderer.DocumentHeight = 3000;
			browser.Render();

			browser.SetScroll(5000, 5000);

			Assert.AreEqual(1200, browser.ScrollX);
			Assert.AreEqual(2400, browser.ScrollY);
			CollectionAssert.Contains(
				renderer.ScrollCalls,
				(1200, 2400));

			browser.SetScroll(-5, -10);

			Assert.AreEqual(0, browser.ScrollX);
			Assert.AreEqual(0, browser.ScrollY);
		}

		[Test]
		public void SetScroll_BeforeInitialize_LogsError()
		{
			WebBrowser cold = new WebBrowser(
				renderer,
				logger);

			cold.SetScroll(10, 10);

			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Browser not initialized")));
		}

		[Test]
		public void ScrollBy_AppliesDeltaFromCurrentPosition()
		{
			renderer.DocumentWidth = 2000;
			renderer.DocumentHeight = 3000;
			browser.Render();

			browser.SetScroll(100, 100);
			browser.ScrollBy(50, 25);

			Assert.AreEqual(150, browser.ScrollX);
			Assert.AreEqual(125, browser.ScrollY);
		}

		[Test]
		public void Hyperlinks_BeforeInitialize_ReturnEmptyAndNull()
		{
			WebBrowser cold = new WebBrowser(
				renderer,
				logger);

			Assert.IsEmpty(cold.GetHyperlinks());
			Assert.IsNull(cold.FindHyperlinkAtPoint(10f, 10f));
		}

		[Test]
		public void Hyperlinks_AfterInitialize_DelegateToRenderer()
		{
			BlitzNativeExtended.BlitzHyperlink link = new BlitzNativeExtended.BlitzHyperlink
			{
				x = 10f,
				y = 20f,
				width = 100f,
				height = 30f,
			};

			renderer.Hyperlinks = new[] { link };
			renderer.HyperlinkAtPoint = link;

			CollectionAssert.AreEqual(
				new[] { link },
				browser.GetHyperlinks());

			BlitzNativeExtended.BlitzHyperlink? found = browser.FindHyperlinkAtPoint(15f, 25f);

			Assert.True(found.HasValue);
			Assert.AreEqual(link, found.Value);
		}

		[Test]
		public void SetUserAgent_BeforeInitialize_DoesNotReachRenderer()
		{
			// A fresh renderer isolates the "no renderer call yet" claim from the
			// shared renderer's initialization-time default preset.
			StubRenderer freshRenderer = new StubRenderer();

			WebBrowser cold = new WebBrowser(
				freshRenderer,
				logger);

			cold.SetUserAgent(BlitzNativeExtended.BlitzUserAgent.ChromeWindows);

			Assert.IsEmpty(freshRenderer.UserAgentPresets);
		}

		[Test]
		public void SetUserAgent_AfterInitialize_RecordsPreset()
		{
			browser.SetUserAgent(BlitzNativeExtended.BlitzUserAgent.ChromeWindows);

			Assert.AreEqual(
				BlitzNativeExtended.BlitzUserAgent.ChromeWindows,
				renderer.UserAgentPresets.Last());
		}

		[Test]
		public void SetCustomUserAgent_BeforeInitialize_DoesNotReachRenderer()
		{
			StubRenderer freshRenderer = new StubRenderer();

			WebBrowser cold = new WebBrowser(
				freshRenderer,
				logger);

			cold.SetCustomUserAgent("custom-agent");

			Assert.IsEmpty(freshRenderer.CustomUserAgents);
		}

		[Test]
		public void SetCustomUserAgent_AfterInitialize_RecordsAgent()
		{
			browser.SetCustomUserAgent("custom-agent");

			Assert.AreEqual(
				"custom-agent",
				renderer.CustomUserAgent);
		}

		[Test]
		public void AddBookmark_RejectsEmptyUrl()
		{
			browser.AddBookmark("Empty", "   ");

			Assert.IsEmpty(browser.GetBookmarks());
			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Cannot bookmark empty URL")));
		}

		[Test]
		public void AddBookmark_DuplicateUrlIgnored()
		{
			browser.AddBookmark("First", "https://example.com");
			browser.AddBookmark("Second", "https://example.com");

			Assert.AreEqual(1, browser.GetBookmarks().Count);
			Assert.AreEqual("First", browser.GetBookmarks()[0].Title);
		}

		[Test]
		public void AddBookmark_NullTitle_FallsBackToUrl()
		{
			browser.AddBookmark(null, "https://example.com");

			Assert.AreEqual(
				"https://example.com",
				browser.GetBookmarks()[0].Title);
		}

		[Test]
		public void RemoveBookmark_OutOfRangeIgnored()
		{
			browser.AddBookmark("One", "https://one.example");

			browser.RemoveBookmark(-1);
			browser.RemoveBookmark(5);

			Assert.AreEqual(1, browser.GetBookmarks().Count);
			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Invalid bookmark index")));
		}

		[Test]
		public void GetBookmarks_ReturnsReadOnlyView()
		{
			browser.AddBookmark("One", "https://one.example");

			Assert.Throws<NotSupportedException>(
				() => ((System.Collections.IList)browser.GetBookmarks()).Add(null));
		}

		[Test]
		public void GetHistory_ReturnsReadOnlyView_AndClearHistoryResets()
		{
			browser.NavigateToUrl("https://a.example");

			Assert.Throws<NotSupportedException>(
				() => ((System.Collections.IList)browser.GetHistory()).Add("x"));

			browser.ClearHistory();

			Assert.IsEmpty(browser.GetHistory());
			Assert.False(browser.CanGoBack);
			Assert.False(browser.CanGoForward);
		}
	}
}