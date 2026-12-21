using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Minimal in-memory logger double for the engine-independent quest tests.
	/// Records every emitted message so error-path formatting can be asserted
	/// without a sink pipeline.
	/// </summary>
	public sealed class TestLogger
		: ILogger
	{
		public List<string> Messages { get; }
			= new List<string>();

		public void Log(
			string message)
		{
			Messages.Add(message);
		}

		public void LogWarning(
			string message)
		{
			Messages.Add(message);
		}

		public void LogError(
			string message)
		{
			Messages.Add(message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}

		public ILogStatement Prepare()
		{
			return new TestLogStatement(this);
		}

		public ILogStatement Prepare(
			Type sourceType)
		{
			return new TestLogStatement(this);
		}

		public ILogStatement Prepare<TSource>()
		{
			return new TestLogStatement(this);
		}

		public ILogStatement Prepare(
			Type sourceType,
			ESeverity severity)
		{
			return new TestLogStatement(this);
		}

		public ILogStatement Prepare<TSource>(
			ESeverity severity)
		{
			return new TestLogStatement(this);
		}
	}

	/// <summary>
	/// Fluent statement double that records terminal operations through the
	/// owning <see cref="TestLogger"/> and returns formatted messages verbatim.
	/// </summary>
	public sealed class TestLogStatement
		: ILogStatement
	{
		private readonly TestLogger logger;

		public TestLogStatement(
			TestLogger logger)
		{
			this.logger = logger;
		}

		public bool IsActive { get { return true; } }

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
			logger.Messages.Add(message);
		}

		public void Log(
			string message,
			object[] arguments)
		{
			logger.Messages.Add(message);
		}

		public void LogWarning(
			string message)
		{
			logger.Messages.Add(message);
		}

		public void LogWarning(
			string message,
			object[] arguments)
		{
			logger.Messages.Add(message);
		}

		public void LogError(
			string message)
		{
			logger.Messages.Add(message);
		}

		public void LogError(
			string message,
			object[] arguments)
		{
			logger.Messages.Add(message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}
	}
}