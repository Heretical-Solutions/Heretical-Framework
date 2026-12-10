namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Prepends the log type / severity as a prefix.
	/// Format: [INFO] message, [WARNING] message, [ERROR] message, etc.
	/// </summary>
	public class LogTypePrefixEnricher
		: ILogEnricher
	{
		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			string prefix;

			switch (entry.LogType)
			{
				case ELogType.LOG:
					prefix = SeverityToPrefix(entry.Severity);
					break;

				case ELogType.WARNING:
					prefix = "[WARNING]";
					break;

				case ELogType.ERROR:
					prefix = "[ERROR]";
					break;

				case ELogType.EXCEPTION_FORMAT:
					prefix = "[EXCEPTION]";
					break;

				default:
					prefix = "[LOG]";
					break;
			}

			entry.Message = string.Concat(
				entry.Message ?? string.Empty,
				prefix,
				" ");
		}

		#endregion

		private static string SeverityToPrefix(
			ESeverity severity)
		{
			switch (severity)
			{
				case ESeverity.VERBOSE:
					return "[VERBOSE]";
				case ESeverity.DEBUG:
					return "[DEBUG]";
				case ESeverity.INFO:
					return "[INFO]";
				case ESeverity.WARNING:
					return "[WARNING]";
				case ESeverity.ERROR:
					return "[ERROR]";
				case ESeverity.FATAL:
					return "[FATAL]";
				default:
					return "[LOG]";
			}
		}
	}
}
