using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Writes log entries to System.Console.
	/// Supports ANSI color codes for terminals that support them.
	/// </summary>
	public class ConsoleSink
		: ILogSink
	{
		private readonly bool useColors;

		/// <summary>
		/// Initializes a new instance of the <see cref="ConsoleSink"/> class.
		/// </summary>
		/// <param name="useColors"></param>
		public ConsoleSink(
			bool useColors = false)
		{
			this.useColors = useColors;
		}

		#region ILogSink

		public void Emit(
			ILogEntry entry)
		{
			string message = FormatMessage(entry);

			if (useColors)
			{
				ConsoleColor originalColor = Console.ForegroundColor;

				try
				{
					Console.ForegroundColor = GetColor(entry);

					Console.WriteLine(message);
				}
				finally
				{
					Console.ForegroundColor = originalColor;
				}
			}
			else
			{
				Console.WriteLine(message);
			}
		}

		public string FormatException(
			ILogEntry entry)
		{
			return FormatMessage(entry);
		}

		#endregion

		private string FormatMessage(
			ILogEntry entry)
		{
			return entry.Message ?? string.Empty;
		}

		private static ConsoleColor GetColor(
			ILogEntry entry)
		{
			switch (entry.LogType)
			{
				case ELogType.ERROR:
				case ELogType.EXCEPTION_FORMAT:
					return ConsoleColor.Red;

				case ELogType.WARNING:
					return ConsoleColor.Yellow;

				default:
					switch (entry.Severity)
					{
						case ESeverity.VERBOSE:
							return ConsoleColor.DarkGray;
						case ESeverity.DEBUG:
							return ConsoleColor.Gray;
						case ESeverity.FATAL:
							return ConsoleColor.DarkRed;
						default:
							return ConsoleColor.White;
					}
			}
		}
	}
}
