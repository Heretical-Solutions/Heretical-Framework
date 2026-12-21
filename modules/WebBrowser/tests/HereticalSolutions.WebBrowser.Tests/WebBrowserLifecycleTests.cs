using System;
using System.Linq;

using HereticalSolutions.Blitz;
using HereticalSolutions.WebBrowser;

using NUnit.Framework;

namespace HereticalSolutions.WebBrowser.Tests
{
	[TestFixture]
	public sealed class WebBrowserLifecycleTests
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
		}

		[Test]
		public void Constructor_NullRenderer_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => new WebBrowser(
					null,
					logger));
		}

		[Test]
		public void Initialize_RendererFailure_ReturnsFalse()
		{
			renderer.InitializeResult = false;

			Assert.False(browser.Initialize());
			Assert.False(browser.IsInitialized);
			Assert.True(renderer.InitializeCalled);
			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Failed to initialize renderer")));
		}

		[Test]
		public void Initialize_Success_AppliesDefaultUserAgentAndLoadsDefaultPage()
		{
			int navigationStarted = 0;
			int pageLoaded = 0;

			browser.NavigationStarted += (s, e) => navigationStarted++;
			browser.PageLoaded += (s, e) => pageLoaded++;

			Assert.True(browser.Initialize());
			Assert.True(browser.IsInitialized);

			Assert.AreEqual(
				BlitzNativeExtended.BlitzUserAgent.FirefoxLinux,
				renderer.UserAgentPresets.Single());

			Assert.AreEqual(1, navigationStarted);
			Assert.AreEqual(1, pageLoaded);
			Assert.AreEqual(DefaultPageUrl, browser.CurrentUrl);
			CollectionAssert.AreEqual(
				new[] { DefaultPageUrl },
				browser.GetHistory());
			CollectionAssert.AreEqual(
				new[] { DefaultPageUrl },
				renderer.LoadedUrlCalls);
			CollectionAssert.Contains(
				renderer.ScrollCalls,
				(0, 0));
		}

		[Test]
		public void Render_BeforeInitialize_ReturnsNull()
		{
			Assert.IsNull(browser.Render());
			Assert.IsNull(browser.GetLastFrame());
		}

		[Test]
		public void Render_AfterInitialize_ReturnsFrame_UpdatesDocumentSize_RaisesFrameRendered()
		{
			byte[] frame = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };

			renderer.RenderResult = frame;
			renderer.DocumentWidth = 2000;
			renderer.DocumentHeight = 3000;

			int frameRendered = 0;
			RenderCompletedEventArgs lastRendered = null;

			browser.FrameRendered += (s, e) =>
			{
				frameRendered++;
				lastRendered = e;
			};

			Assert.True(browser.Initialize());

			byte[] rendered = browser.Render();

			Assert.AreSame(frame, rendered);
			Assert.AreSame(frame, browser.GetLastFrame());
			Assert.AreEqual(2000u, browser.DocumentWidth);
			Assert.AreEqual(3000u, browser.DocumentHeight);
			Assert.AreEqual(1, frameRendered);
			Assert.True(lastRendered.Success);
			Assert.AreEqual(PixelFormat.RGBA8, lastRendered.Format);
		}

		[Test]
		public void LoadHtml_BeforeInitialize_DoesNotReachRenderer()
		{
			browser.LoadHtml("<b>hi</b>");

			Assert.IsEmpty(renderer.LoadedHtmlCalls);
			Assert.IsTrue(
				logger.Entries.Any(
					e => e.Contains("Browser not initialized")));
		}

		[Test]
		public void LoadHtml_AfterInitialize_DelegatesAndResetsCurrentUrl()
		{
			int pageLoaded = 0;

			browser.PageLoaded += (s, e) => pageLoaded++;

			Assert.True(browser.Initialize());
			Assert.AreEqual(DefaultPageUrl, browser.CurrentUrl);

			browser.LoadHtml("<b>hi</b>");

			CollectionAssert.AreEqual(
				new[] { "<b>hi</b>" },
				renderer.LoadedHtmlCalls);
			Assert.AreEqual("about:blank", browser.CurrentUrl);
			Assert.AreEqual(2, pageLoaded);
		}

		[Test]
		public void Dispose_BeforeInitialize_IsNoOp()
		{
			browser.Dispose();

			Assert.False(renderer.DisposeCalled);
		}

		[Test]
		public void Dispose_AfterInitialize_UnsubscribesAndDisposesRenderer()
		{
			int pageLoaded = 0;

			browser.PageLoaded += (s, e) => pageLoaded++;

			Assert.True(browser.Initialize());

			// Initialization itself loads the default page through the renderer,
			// which raises DocumentLoaded once; capture that baseline.
			int baseline = pageLoaded;
			Assert.AreEqual(1, baseline);

			renderer.RaiseDocumentLoaded(true);
			Assert.AreEqual(baseline + 1, pageLoaded);

			browser.Dispose();

			Assert.True(renderer.DisposeCalled);
			Assert.False(browser.IsInitialized);
			Assert.IsNull(browser.GetLastFrame());

			renderer.RaiseDocumentLoaded(true);
			Assert.AreEqual(baseline + 1, pageLoaded);
		}
	}
}