using System;
using System.Collections.Generic;

using HereticalSolutions.Blitz;
using HereticalSolutions.WebBrowser;

namespace HereticalSolutions.WebBrowser.Tests
{
	/// <summary>
	/// In-memory IHTMLRenderer test double. It records every call the browser
	/// makes and lets each test steer initialization, URL-loading support,
	/// render output, and document size, so the engine-independent browser
	/// surface is exercised without the native Blitz library.
	/// </summary>
	public sealed class StubRenderer
		: IHTMLRenderer
	{
		public List<string> LoadedHtmlCalls { get; } = new List<string>();

		public List<string> LoadedUrlCalls { get; } = new List<string>();

		public List<BlitzNativeExtended.BlitzUserAgent> UserAgentPresets { get; } = new List<BlitzNativeExtended.BlitzUserAgent>();

		public List<string> CustomUserAgents { get; } = new List<string>();

		public List<(int X, int Y)> ScrollCalls { get; } = new List<(int, int)>();

		public List<(string File, string Url)> BaseUrlCalls { get; } = new List<(string, string)>();

		public List<uint> WaitForResourceTimeouts { get; } = new List<uint>();

		public bool InitializeResult { get; set; } = true;

		public bool SupportsUrlLoading { get; set; } = true;

		public byte[] RenderResult { get; set; } = Array.Empty<byte>();

		public uint DocumentWidth { get; set; }

		public uint DocumentHeight { get; set; }

		public BlitzNativeExtended.BlitzHyperlink[] Hyperlinks { get; set; } = Array.Empty<BlitzNativeExtended.BlitzHyperlink>();

		public BlitzNativeExtended.BlitzHyperlink? HyperlinkAtPoint { get; set; }

		public bool InitializeCalled { get; private set; }

		public bool DisposeCalled { get; private set; }

		public string CustomUserAgent => CustomUserAgents.Count > 0 ? CustomUserAgents[CustomUserAgents.Count - 1] : null;

		public event EventHandler<DocumentLoadedEventArgs> DocumentLoaded;

		public event EventHandler<RenderCompletedEventArgs> RenderCompleted;

		private uint width = 800;

		private uint height = 600;

		public List<uint> ViewportAssignments { get; } = new List<uint>();

		public uint Width
		{
			get => width;
			set
			{
				width = value;

				ViewportAssignments.Add(value);
			}
		}

		public uint Height
		{
			get => height;
			set
			{
				height = value;

				ViewportAssignments.Add(value);
			}
		}

		public string Version => "stub-1.0";

		public bool Initialize()
		{
			InitializeCalled = true;

			return InitializeResult;
		}

		public void LoadHtml(
			string html)
		{
			LoadedHtmlCalls.Add(html);

			DocumentLoaded?.Invoke(
				this,
				new DocumentLoadedEventArgs
				{
					Success = true,
				});
		}

		public void LoadUrl(
			string url)
		{
			LoadedUrlCalls.Add(url);

			DocumentLoaded?.Invoke(
				this,
				new DocumentLoadedEventArgs
				{
					Success = true,
				});
		}

		public byte[] Render(
			PixelFormat format = PixelFormat.RGBA8)
		{
			RenderCompleted?.Invoke(
				this,
				new RenderCompletedEventArgs
				{
					PixelData = RenderResult,
					Width = (int)Width,
					Height = (int)Height,
					Format = format,
					Success = true,
				});

			return RenderResult;
		}

		public void SetScroll(
			int x,
			int y)
		{
			ScrollCalls.Add((x, y));
		}

		public void GetDocumentSize(
			out uint width,
			out uint height)
		{
			width = DocumentWidth;

			height = DocumentHeight;
		}

		public void SetUserAgentPreset(
			BlitzNativeExtended.BlitzUserAgent preset)
		{
			UserAgentPresets.Add(preset);
		}

		public void SetUserAgentCustom(
			string userAgent)
		{
			CustomUserAgents.Add(userAgent);
		}

		public BlitzNativeExtended.BlitzHyperlink[] GetHyperlinks()
		{
			return Hyperlinks;
		}

		public BlitzNativeExtended.BlitzHyperlink? FindHyperlinkAtPoint(
			float x,
			float y)
		{
			return HyperlinkAtPoint;
		}

		public void WaitForResources(
			uint timeoutSeconds)
		{
			WaitForResourceTimeouts.Add(timeoutSeconds);
		}

		public void SetBaseUrlFromFile(
			string filePath)
		{
			BaseUrlCalls.Add((filePath, null));
		}

		public void SetBaseUrlFromUrl(
			string url)
		{
			BaseUrlCalls.Add((null, url));
		}

		public void RaiseDocumentLoaded(
			bool success,
			string error = null)
		{
			DocumentLoaded?.Invoke(
				this,
				new DocumentLoadedEventArgs
				{
					Success = success,
					Error = error,
				});
		}

		public void RaiseRenderCompleted(
			bool success,
			string error = null)
		{
			RenderCompleted?.Invoke(
				this,
				new RenderCompletedEventArgs
				{
					Success = success,
					Error = error,
				});
		}

		public void Dispose()
		{
			DisposeCalled = true;
		}
	}
}