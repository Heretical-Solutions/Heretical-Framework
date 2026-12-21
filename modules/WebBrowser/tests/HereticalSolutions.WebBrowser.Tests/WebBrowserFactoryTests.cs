using HereticalSolutions.WebBrowser;

using NUnit.Framework;

namespace HereticalSolutions.WebBrowser.Tests
{
	[TestFixture]
	public sealed class WebBrowserFactoryTests
	{
		[Test]
		public void CreateBrowser_ReturnsConfiguredUninitializedBrowser()
		{
			// The factory only constructs the BlitzRenderer wrapper; the native
			// library is untouched until Initialize/Render, so this stays hermetic.
			IWebBrowser browser = WebBrowserFactory.CreateBrowser(
				1024,
				768,
				new RecordingLogger());

			Assert.IsNotNull(browser);
			Assert.False(browser.IsInitialized);
			Assert.AreEqual(1024u, browser.Width);
			Assert.AreEqual(768u, browser.Height);
			Assert.AreEqual("about:blank", browser.CurrentUrl);
			Assert.IsFalse(browser.CanGoBack);
			Assert.IsFalse(browser.CanGoForward);
			Assert.IsEmpty(browser.GetBookmarks());
			Assert.IsEmpty(browser.GetHistory());
		}
	}
}