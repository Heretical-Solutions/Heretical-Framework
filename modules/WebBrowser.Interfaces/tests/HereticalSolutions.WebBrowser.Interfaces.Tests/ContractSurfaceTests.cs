using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using HereticalSolutions.Blitz;
using HereticalSolutions.WebBrowser;

using NUnit.Framework;

namespace HereticalSolutions.WebBrowser.Interfaces.Tests
{
	[TestFixture]
	public sealed class ContractSurfaceTests
	{
		private static readonly string[] ExpectedWebBrowserMembers =
		{
			"IsInitialized",
			"CurrentUrl",
			"Width",
			"Height",
			"DocumentWidth",
			"DocumentHeight",
			"ScrollX",
			"ScrollY",
			"CanGoBack",
			"CanGoForward",
			"Initialize",
			"Render",
			"LoadHtml",
			"NavigateToUrl",
			"Reload",
			"GoBack",
			"GoForward",
			"Resize",
			"SetScroll",
			"ScrollBy",
			"GetHyperlinks",
			"FindHyperlinkAtPoint",
			"SetUserAgent",
			"SetCustomUserAgent",
			"GetBookmarks",
			"AddBookmark",
			"RemoveBookmark",
			"GetHistory",
			"ClearHistory",
			"PageLoaded",
			"FrameRendered",
			"NavigationStarted",
			"ErrorOccurred",
		};

		private static readonly string[] ExpectedRendererMembers =
		{
			"DocumentLoaded",
			"RenderCompleted",
			"Width",
			"Height",
			"Version",
			"Initialize",
			"LoadHtml",
			"SupportsUrlLoading",
			"LoadUrl",
			"Render",
			"SetScroll",
			"GetDocumentSize",
			"SetUserAgentPreset",
			"SetUserAgentCustom",
			"GetHyperlinks",
			"FindHyperlinkAtPoint",
			"WaitForResources",
			"SetBaseUrlFromFile",
			"SetBaseUrlFromUrl",
		};

		[Test]
		public void IWebBrowser_DeclaresExpectedSurface()
		{
			HashSet<string> declared = DeclaredMemberNames(typeof(IWebBrowser));

			foreach (string member in ExpectedWebBrowserMembers)
			{
				Assert.True(
					declared.Contains(member),
					$"IWebBrowser does not declare '{member}'");
			}

			Assert.True(typeof(IDisposable).IsAssignableFrom(typeof(IWebBrowser)));
		}

		[Test]
		public void IHTMLRenderer_DeclaresExpectedSurface()
		{
			HashSet<string> declared = DeclaredMemberNames(typeof(IHTMLRenderer));

			foreach (string member in ExpectedRendererMembers)
			{
				Assert.True(
					declared.Contains(member),
					$"IHTMLRenderer does not declare '{member}'");
			}

			Assert.True(typeof(IDisposable).IsAssignableFrom(typeof(IHTMLRenderer)));
		}

		[Test]
		public void ContractTypes_LiveInTheInterfacesAssembly()
		{
			Assembly interfacesAssembly = typeof(IWebBrowser).Assembly;

			Assert.AreEqual(
				"HereticalSolutions.WebBrowser.Interfaces",
				interfacesAssembly.GetName().Name);

			Type[] contractTypes =
			{
				typeof(IWebBrowser),
				typeof(IHTMLRenderer),
				typeof(Bookmark),
				typeof(PixelFormat),
				typeof(DocumentLoadedEventArgs),
				typeof(ErrorOccurredEventArgs),
				typeof(NavigationStartedEventArgs),
				typeof(RenderCompletedEventArgs),
			};

			foreach (Type type in contractTypes)
			{
				Assert.AreEqual(
					interfacesAssembly,
					type.Assembly,
					$"{type.Name} is not carried by the contracts package");
			}
		}

		[Test]
		public void MinimalWebBrowserImplementation_IsUsableThroughTheContract()
		{
			IWebBrowser contract = new MinimalWebBrowser();
			MinimalWebBrowser browser = (MinimalWebBrowser)contract;

			Assert.False(browser.IsInitialized);
			Assert.True(browser.Initialize());
			Assert.True(browser.IsInitialized);
			Assert.AreEqual("about:blank", browser.CurrentUrl);

			browser.LoadHtml("<html></html>");
			Assert.AreEqual("<html></html>", browser.LoadedHtml);

			Task navigation = browser.NavigateToUrl("https://example.com");
			Assert.DoesNotThrow(() => navigation.Wait());
			Assert.AreEqual("https://example.com", browser.CurrentUrl);

			browser.AddBookmark("Example", "https://example.com");
			Assert.AreEqual(1, browser.GetBookmarks().Count);
			browser.RemoveBookmark(0);
			Assert.AreEqual(0, browser.GetBookmarks().Count);

			browser.SetScroll(10, 20);
			Assert.AreEqual(10, browser.ScrollX);
			Assert.AreEqual(20, browser.ScrollY);

			browser.Render();
			Assert.AreEqual(1, browser.FrameRenderedCount);

			browser.RemoveBookmark(5);
			Assert.AreEqual(1, browser.ErrorOccurredCount);

			((IDisposable)contract).Dispose();

			Assert.False(browser.IsInitialized);
		}

		private static HashSet<string> DeclaredMemberNames(Type type)
		{
			return type
				.GetMembers(BindingFlags.Public | BindingFlags.Instance)
				.Select(member => member.Name)
				.ToHashSet();
		}

		/// <summary>
		/// Minimal in-memory implementation proving the IWebBrowser contract is
		/// implementable by consumers without any native dependency.
		/// </summary>
		private sealed class MinimalWebBrowser
			: IWebBrowser
		{
			private readonly List<Bookmark> bookmarks = new List<Bookmark>();

			private readonly List<string> history = new List<string>();

			private bool initialized;

			public string LoadedHtml { get; private set; }

			public int FrameRenderedCount { get; private set; }

			public int ErrorOccurredCount { get; private set; }

			public bool IsInitialized => initialized;

			public string CurrentUrl { get; private set; } = "about:blank";

			public uint Width => 0;

			public uint Height => 0;

			public uint DocumentWidth => 0;

			public uint DocumentHeight => 0;

			public int ScrollX { get; private set; }

			public int ScrollY { get; private set; }

			public bool CanGoBack => false;

			public bool CanGoForward => false;

			public event EventHandler<DocumentLoadedEventArgs> PageLoaded;

			public event EventHandler<RenderCompletedEventArgs> FrameRendered;

			public event EventHandler<NavigationStartedEventArgs> NavigationStarted;

			public event EventHandler<ErrorOccurredEventArgs> ErrorOccurred;

			public bool Initialize()
			{
				initialized = true;

				return true;
			}

			public byte[] Render()
			{
				FrameRenderedCount++;

				FrameRendered?.Invoke(
					this,
					new RenderCompletedEventArgs
					{
						Success = true,
					});

				return Array.Empty<byte>();
			}

			public void LoadHtml(
				string html)
			{
				LoadedHtml = html;

				PageLoaded?.Invoke(
					this,
					new DocumentLoadedEventArgs
					{
						Success = true,
					});
			}

			public Task NavigateToUrl(
				string url)
			{
				history.Add(url);

				CurrentUrl = url;

				NavigationStarted?.Invoke(
					this,
					new NavigationStartedEventArgs
					{
						Url = url,
					});

				return Task.CompletedTask;
			}

			public void Reload()
			{
			}

			public void GoBack()
			{
			}

			public void GoForward()
			{
			}

			public void Resize(
				uint width,
				uint height)
			{
			}

			public void SetScroll(
				int x,
				int y)
			{
				ScrollX = x;

				ScrollY = y;
			}

			public void ScrollBy(
				int deltaX,
				int deltaY)
			{
				SetScroll(
					ScrollX + deltaX,
					ScrollY + deltaY);
			}

			public BlitzNativeExtended.BlitzHyperlink[] GetHyperlinks()
			{
				return Array.Empty<BlitzNativeExtended.BlitzHyperlink>();
			}

			public BlitzNativeExtended.BlitzHyperlink? FindHyperlinkAtPoint(
				float x,
				float y)
			{
				return null;
			}

			public void SetUserAgent(
				BlitzNativeExtended.BlitzUserAgent preset)
			{
			}

			public void SetCustomUserAgent(
				string userAgent)
			{
			}

			public IReadOnlyList<Bookmark> GetBookmarks()
			{
				return bookmarks.AsReadOnly();
			}

			public void AddBookmark(
				string title,
				string url)
			{
				bookmarks.Add(
					new Bookmark(
						title,
						url));
			}

			public void RemoveBookmark(
				int index)
			{
				if (index < 0
					|| index >= bookmarks.Count)
				{
					ErrorOccurredCount++;

					ErrorOccurred?.Invoke(
						this,
						new ErrorOccurredEventArgs
						{
							Error = $"Invalid bookmark index: {index}",
						});

					return;
				}

				bookmarks.RemoveAt(index);
			}

			public IReadOnlyList<string> GetHistory()
			{
				return history.AsReadOnly();
			}

			public void ClearHistory()
			{
				history.Clear();
			}

			public void Dispose()
			{
				initialized = false;
			}
		}
	}
}