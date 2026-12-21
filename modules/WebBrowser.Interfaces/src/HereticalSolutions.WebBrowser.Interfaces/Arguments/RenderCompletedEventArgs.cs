using System;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Event arguments for rendering completion.
	/// </summary>
	public class RenderCompletedEventArgs
		: EventArgs
	{
		public byte[] PixelData { get; set; }

		public int Width { get; set; }

		public int Height { get; set; }

		public PixelFormat Format { get; set; }

		public bool Success { get; set; }

		public string Error { get; set; }
	}
}
