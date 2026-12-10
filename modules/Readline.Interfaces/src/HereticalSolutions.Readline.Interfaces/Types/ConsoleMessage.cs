using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Represents a message in the console output.
	/// </summary>
	public class ConsoleMessage
	{
		public string Text { get; }

		public ConsoleColor Color { get; }

		public DateTime Timestamp { get; }

		public ConsoleMessageType Type { get; }

		public ConsoleMessage(
			string text,
			ConsoleColor color = ConsoleColor.Default,
			ConsoleMessageType type = ConsoleMessageType.Normal)
		{
			Text = text ?? string.Empty;

			Color = color;

			Timestamp = DateTime.Now;

			Type = type;
		}
	}
}
