using System;
using System.Collections.Generic;

namespace HereticalSolutions.Logging
{
	public class LogEntry
		: ILogEntry
	{
		private Dictionary<string, object> metadata;

		public LogEntry()
		{
			metadata = new Dictionary<string, object>();

			Cleanup();
		}

		#region ILogEntry

		public ESeverity Severity { get; set; }

		public ELogType LogType { get; set; }

		public Type SourceType { get; set; }

		public string SourceName { get; set; }

		public string Message { get; set; }

		public DateTime Timestamp { get; set; }

		public int ThreadId { get; set; }

		#region Metadata

		public ILogEntry AddMetadata(
			string key,
			object value)
		{
			metadata[key] = value;

			return this;
		}

		public bool HasMetadata(
			string key)
		{
			return metadata.ContainsKey(key);
		}

		public object GetMetadata(
			string key)
		{
			metadata.TryGetValue(
				key,
				out var value);

			return value;
		}

		public TValue GetMetadata<TValue>(
			string key)
		{
			if (metadata.TryGetValue(
				key,
				out var value)
				&& value is TValue typedValue)
			{
				return typedValue;
			}

			return default;
		}

		public IReadOnlyDictionary<string, object> AllMetadata => metadata;

		#endregion

		public void Cleanup()
		{
			Severity = ESeverity.INFO;

			LogType = ELogType.LOG;

			SourceType = null;

			SourceName = null;

			Message = null;

			Timestamp = default;

			ThreadId = 0;

			metadata.Clear();
		}

		#endregion
	}
}
