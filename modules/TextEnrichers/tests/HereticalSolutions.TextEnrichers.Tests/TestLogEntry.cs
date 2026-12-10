using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.TextEnrichers.Tests
{
	internal sealed class TestLogEntry : ILogEntry
	{
		private readonly Dictionary<string, object> metadata = new Dictionary<string, object>();

		public ESeverity Severity { get; set; }

		public ELogType LogType { get; set; }

		public Type SourceType { get; set; }

		public string SourceName { get; set; }

		public string Message { get; set; }

		public DateTime Timestamp { get; set; }

		public int ThreadId { get; set; }

		public IReadOnlyDictionary<string, object> AllMetadata => metadata;

		public ILogEntry AddMetadata(string key, object value)
		{
			metadata[key] = value;
			return this;
		}

		public bool HasMetadata(string key)
		{
			return metadata.ContainsKey(key);
		}

		public object GetMetadata(string key)
		{
			return metadata.TryGetValue(key, out var value) ? value : null;
		}

		public TValue GetMetadata<TValue>(string key)
		{
			return (TValue)GetMetadata(key);
		}

		public void Cleanup()
		{
			metadata.Clear();
			Message = null;
		}
	}
}
