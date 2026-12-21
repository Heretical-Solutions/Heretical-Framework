using System;
using System.Collections.Generic;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests.Fakes
{
	/// <summary>
	/// Recording ILogger stub: captures simple-path messages so driver
	/// diagnostics can be asserted without a logging implementation.
	/// </summary>
	public class RecordingLogger : ILogger
	{
		public List<string> Messages { get; } = new List<string>();

		public void Log(string message) => Messages.Add(message);

		public void LogWarning(string message) => Messages.Add(message);

		public void LogError(string message) => Messages.Add(message);

		public string FormatException(string message) => message;

		public ILogStatement Prepare() => new RecordingStatement(this);

		public ILogStatement Prepare(Type sourceType) => new RecordingStatement(this);

		public ILogStatement Prepare<TSource>() => new RecordingStatement(this);

		public ILogStatement Prepare(Type sourceType, ESeverity severity) => new RecordingStatement(this);

		public ILogStatement Prepare<TSource>(ESeverity severity) => new RecordingStatement(this);

		private sealed class RecordingStatement : ILogStatement
		{
			private readonly RecordingLogger owner;

			public RecordingStatement(RecordingLogger owner)
			{
				this.owner = owner;
			}

			public bool IsActive => true;

			public ILogStatement SetSeverity(ESeverity severity) => this;
			public ILogStatement SetSource(Type sourceType) => this;
			public ILogStatement SetSource<TSource>() => this;
			public ILogStatement SetSource(string sourceName) => this;
			public ILogStatement AddStackTrace() => this;
			public ILogStatement AddMetadata(string key, object value) => this;

			public void Log(string message) => owner.Messages.Add(message);
			public void Log(string message, object[] arguments) => owner.Messages.Add(message);
			public void LogWarning(string message) => owner.Messages.Add(message);
			public void LogWarning(string message, object[] arguments) => owner.Messages.Add(message);
			public void LogError(string message) => owner.Messages.Add(message);
			public void LogError(string message, object[] arguments) => owner.Messages.Add(message);
			public string FormatException(string message) => message;
		}
	}
}