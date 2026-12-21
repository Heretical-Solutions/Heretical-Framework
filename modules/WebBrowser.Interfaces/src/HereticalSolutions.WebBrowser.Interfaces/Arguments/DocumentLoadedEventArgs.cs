using System;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Event arguments for document load.
	/// </summary>
	public class DocumentLoadedEventArgs
		: EventArgs
	{
		public bool Success { get; set; }

		public string Error { get; set; }
	}
}
