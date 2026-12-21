using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// Minimal ILogger/ILogStatement pair that records terminal calls, so the
	/// ticket worker and controller logging wiring can be exercised without a
	/// console sink in the test output (the Codegen/Linter LoggingStubs
	/// precedent).
	/// </summary>
	public sealed class RecordingLogger : ILogger
	{
		public List<string> Entries { get; } = new List<string>();

		public void Log(
			string message)
		{
			Entries.Add("LOG " + message);
		}

		public void LogWarning(
			string message)
		{
			Entries.Add("WARNING " + message);
		}

		public void LogError(
			string message)
		{
			Entries.Add("ERROR " + message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}

		public ILogStatement Prepare()
		{
			return new RecordingLogStatement(Entries);
		}

		public ILogStatement Prepare(
			Type sourceType)
		{
			return new RecordingLogStatement(Entries);
		}

		public ILogStatement Prepare<TSource>()
		{
			return new RecordingLogStatement(Entries);
		}

		public ILogStatement Prepare(
			Type sourceType,
			ESeverity severity)
		{
			return new RecordingLogStatement(Entries);
		}

		public ILogStatement Prepare<TSource>(
			ESeverity severity)
		{
			return new RecordingLogStatement(Entries);
		}
	}

	public sealed class RecordingLogStatement : ILogStatement
	{
		private readonly List<string> entries;

		public RecordingLogStatement(
			List<string> entries)
		{
			this.entries = entries;
		}

		public bool IsActive => true;

		public ILogStatement SetSeverity(
			ESeverity severity)
		{
			return this;
		}

		public ILogStatement SetSource(
			Type sourceType)
		{
			return this;
		}

		public ILogStatement SetSource<TSource>()
		{
			return this;
		}

		public ILogStatement SetSource(
			string sourceName)
		{
			return this;
		}

		public ILogStatement AddStackTrace()
		{
			return this;
		}

		public ILogStatement AddMetadata(
			string key,
			object value)
		{
			return this;
		}

		public void Log(
			string message)
		{
			entries.Add("LOG " + message);
		}

		public void Log(
			string message,
			object[] arguments)
		{
			entries.Add("LOG " + message);
		}

		public void LogWarning(
			string message)
		{
			entries.Add("WARNING " + message);
		}

		public void LogWarning(
			string message,
			object[] arguments)
		{
			entries.Add("WARNING " + message);
		}

		public void LogError(
			string message)
		{
			entries.Add("ERROR " + message);
		}

		public void LogError(
			string message,
			object[] arguments)
		{
			entries.Add("ERROR " + message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}
	}
}