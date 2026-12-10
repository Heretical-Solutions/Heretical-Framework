namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Generates a rich text variant of the message for Unity console.
	/// Colors the message based on log type / severity.
	/// The rich text is stored in metadata so the plain-text message
	/// remains untouched for non-Unity sinks.
	/// </summary>
	public class UnityRichTextEnricher
		: ILogEnricher
	{
		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			string color = GetColor(entry);

			if (color != null)
			{
				string richText = string.Concat(
					"<color=",
					color,
					">",
					entry.Message,
					"</color>");

				entry.AddMetadata(
					LoggingConstants.METADATA_KEY_RICH_TEXT,
					richText);
			}
		}

		#endregion

		private static string GetColor(
			ILogEntry entry)
		{
			switch (entry.LogType)
			{
				case ELogType.ERROR:
				case ELogType.EXCEPTION_FORMAT:
					return "#FF4444";

				case ELogType.WARNING:
					return "#FFAA00";

				default:
					switch (entry.Severity)
					{
						case ESeverity.VERBOSE:
							return "#888888";
						case ESeverity.DEBUG:
							return "#AAAAAA";
						case ESeverity.FATAL:
							return "#FF0000";
						default:
							return null; // No coloring for INFO
					}
			}
		}
	}
}
