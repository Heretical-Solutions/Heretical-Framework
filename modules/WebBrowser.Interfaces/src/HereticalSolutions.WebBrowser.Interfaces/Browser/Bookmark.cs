using System;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Represents a bookmark entry.
	/// </summary>
	public class Bookmark
	{
		public string Title { get; set; }

		public string Url { get; set; }

		public DateTime Created { get; set; }

		public Bookmark()
		{
			Created = DateTime.Now;
		}

		public Bookmark(
			string title,
			string url)
		{
			Title = title;

			Url = url;

			Created = DateTime.Now;
		}
	}
}
