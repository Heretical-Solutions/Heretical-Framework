using System;

using HereticalSolutions.WebBrowser;

using NUnit.Framework;

namespace HereticalSolutions.WebBrowser.Interfaces.Tests
{
	[TestFixture]
	public sealed class DataContractTests
	{
		[Test]
		public void PixelFormat_DeclaresValuesInSourceOrder()
		{
			Assert.AreEqual(0, (int)PixelFormat.RGBA8);
			Assert.AreEqual(1, (int)PixelFormat.BGRA8);
			Assert.AreEqual(2, (int)PixelFormat.RGB8);
			Assert.AreEqual(3, Enum.GetValues(typeof(PixelFormat)).Length);
		}

		[Test]
		public void PixelFormat_RoundTripsThroughInt()
		{
			foreach (PixelFormat format in Enum.GetValues(typeof(PixelFormat)))
			{
				Assert.AreEqual(format, (PixelFormat)Enum.ToObject(typeof(PixelFormat), (int)format));
			}
		}

		[Test]
		public void Bookmark_DefaultConstructor_StampsCreationTime()
		{
			DateTime before = DateTime.Now;
			Bookmark bookmark = new Bookmark();
			DateTime after = DateTime.Now;

			Assert.GreaterOrEqual(bookmark.Created, before);
			Assert.LessOrEqual(bookmark.Created, after);
			Assert.IsNull(bookmark.Title);
			Assert.IsNull(bookmark.Url);
		}

		[Test]
		public void Bookmark_ParameterizedConstructor_SetsTitleAndUrl()
		{
			DateTime before = DateTime.Now;
			Bookmark bookmark = new Bookmark("Example", "https://example.com");
			DateTime after = DateTime.Now;

			Assert.AreEqual("Example", bookmark.Title);
			Assert.AreEqual("https://example.com", bookmark.Url);
			Assert.GreaterOrEqual(bookmark.Created, before);
			Assert.LessOrEqual(bookmark.Created, after);
		}

		[Test]
		public void Bookmark_Setters_RoundTrip()
		{
			Bookmark bookmark = new Bookmark();

			bookmark.Title = "Docs";
			bookmark.Url = "https://docs.example.com";

			Assert.AreEqual("Docs", bookmark.Title);
			Assert.AreEqual("https://docs.example.com", bookmark.Url);
		}
	}
}