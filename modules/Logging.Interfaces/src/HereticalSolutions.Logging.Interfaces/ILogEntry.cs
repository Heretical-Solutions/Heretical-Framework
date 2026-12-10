using System;
using System.Collections.Generic;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Structured log data that flows through the pipeline.
	/// Poolable — obtained from ILogEntryPool, returned after sinks consume it.
	/// </summary>
	public interface ILogEntry
	{
		ESeverity Severity { get; set; }

		ELogType LogType { get; set; }

		Type SourceType { get; set; }

		string SourceName { get; set; }

		string Message { get; set; }

		DateTime Timestamp { get; set; }

		int ThreadId { get; set; }

		#region Metadata

		ILogEntry AddMetadata(
			string key,
			object value);

		bool HasMetadata(
			string key);

		object GetMetadata(
			string key);

		TValue GetMetadata<TValue>(
			string key);

		IReadOnlyDictionary<string, object> AllMetadata { get; }

		#endregion

		/// <summary>
		/// Resets all fields to defaults for pool reuse.
		/// </summary>
		void Cleanup();
	}
}
