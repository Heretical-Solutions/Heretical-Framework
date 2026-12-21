using System;
using System.Reflection;
using HereticalSolutions.Logging;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Factory for creating web browser instances without loading native types until needed.
	/// Uses reflection to delay type loading and prevent domain reload crashes.
	/// </summary>
	public static class WebBrowserFactory
	{
		/// <summary>
		/// Create a web browser instance.
		/// Only loads native library types when this is called, not when class is referenced.
		/// </summary>
		/// <returns></returns>
		public static IWebBrowser CreateBrowser(
			uint width,
			uint height,
			ILogger logger)
		{
			return new WebBrowser(
				new BlitzRenderer(
					width,
					height),
				logger);
		}
	}
}
