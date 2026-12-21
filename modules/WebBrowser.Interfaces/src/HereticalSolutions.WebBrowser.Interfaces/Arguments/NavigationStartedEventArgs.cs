using System;

namespace HereticalSolutions.WebBrowser
{
	public class NavigationStartedEventArgs
		: EventArgs
	{
		public string Url { get; set; }
	}
}
