using System;

using HereticalSolutions.WebBrowser;

using NUnit.Framework;

namespace HereticalSolutions.WebBrowser.Interfaces.Tests
{
	[TestFixture]
	public sealed class EventArgsTests
	{
		[Test]
		public void DocumentLoadedEventArgs_RoundTripsProperties()
		{
			var args = new DocumentLoadedEventArgs
			{
				Success = true,
				Error = null,
			};

			Assert.True(args.Success);
			Assert.IsNull(args.Error);

			args.Success = false;
			args.Error = "parse failure";

			Assert.False(args.Success);
			Assert.AreEqual("parse failure", args.Error);
		}

		[Test]
		public void ErrorOccurredEventArgs_RoundTripsError()
		{
			var args = new ErrorOccurredEventArgs
			{
				Error = "network down",
			};

			Assert.AreEqual("network down", args.Error);
		}

		[Test]
		public void NavigationStartedEventArgs_RoundTripsUrl()
		{
			var args = new NavigationStartedEventArgs
			{
				Url = "https://example.com",
			};

			Assert.AreEqual("https://example.com", args.Url);
		}

		[Test]
		public void RenderCompletedEventArgs_RoundTripsProperties()
		{
			byte[] pixels = { 1, 2, 3, 4 };

			var args = new RenderCompletedEventArgs
			{
				PixelData = pixels,
				Width = 640,
				Height = 480,
				Format = PixelFormat.RGBA8,
				Success = true,
				Error = null,
			};

			Assert.AreSame(pixels, args.PixelData);
			Assert.AreEqual(640, args.Width);
			Assert.AreEqual(480, args.Height);
			Assert.AreEqual(PixelFormat.RGBA8, args.Format);
			Assert.True(args.Success);
			Assert.IsNull(args.Error);
		}

		[Test]
		public void AllEventArgsTypes_DeriveFromEventArgs()
		{
			Assert.True(typeof(EventArgs).IsAssignableFrom(typeof(DocumentLoadedEventArgs)));
			Assert.True(typeof(EventArgs).IsAssignableFrom(typeof(ErrorOccurredEventArgs)));
			Assert.True(typeof(EventArgs).IsAssignableFrom(typeof(NavigationStartedEventArgs)));
			Assert.True(typeof(EventArgs).IsAssignableFrom(typeof(RenderCompletedEventArgs)));
		}
	}
}