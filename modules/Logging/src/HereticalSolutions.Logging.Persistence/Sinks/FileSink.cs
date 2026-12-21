using System;

using HereticalSolutions.Persistence;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Writes log entries to a file. Each entry is serialized as a raw
	/// string and appended as a line to the configured text file.
	/// Thread safety should be added via SinkWithSemaphore wrapper if needed.
	/// </summary>
	public class FileSink
		: ILogSink,
		  IDisposable
	{
		private readonly ISerializer serializer;

		public FileSink(
			ISerializer serializer)
		{
			this.serializer = serializer;
		}

		public ISerializer Serializer => serializer;

		#region ILogSink

		/// <inheritdoc/>
		public void Emit(
			ILogEntry entry)
		{
			if (serializer == null)
			{
				return;
			}

			try
			{
				SerializeOnNewLine(
					FormatMessage(entry));
			}
			catch
			{
				// File sinks must never throw
			}
		}

		/// <inheritdoc/>
		public string FormatException(
			ILogEntry entry)
		{
			return FormatMessage(entry);
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
		}

		#endregion

		private string FormatMessage(
			ILogEntry entry)
		{
			return entry.Message ?? string.Empty;
		}

		private void SerializeOnNewLine(
			string value)
		{
			serializer.Serialize<string>(
				$"{value}\n");
		}
	}
}