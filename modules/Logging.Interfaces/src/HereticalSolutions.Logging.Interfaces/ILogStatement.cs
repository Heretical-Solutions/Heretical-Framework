using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Fluent chain returned by ILogger.Prepare().
	/// If the log is filtered at Prepare() time, a NullLogStatement is returned
	/// that no-ops all methods — zero allocation, zero string building.
	/// </summary>
	public interface ILogStatement
	{
		/// <summary>
		/// Gets a value indicating whether whether this statement will actually emit a log.
		/// False for NullLogStatement (early return path).
		/// </summary>
		bool IsActive { get; }

		ILogStatement SetSeverity(
			ESeverity severity);

		ILogStatement SetSource(
			Type sourceType);

		ILogStatement SetSource<TSource>();

		ILogStatement SetSource(
			string sourceName);

		ILogStatement AddStackTrace();

		ILogStatement AddMetadata(
			string key,
			object value);

		#region Terminal operations

		void Log(
			string message);

		void Log(
			string message,
			object[] arguments);

		void LogWarning(
			string message);

		void LogWarning(
			string message,
			object[] arguments);

		void LogError(
			string message);

		void LogError(
			string message,
			object[] arguments);

		/// <summary>
		/// Formats an exception message through the same enrichment pipeline
		/// but returns the string instead of emitting to sinks.
		/// Never throws on its own.
		/// </summary>
		/// <returns></returns>
		string FormatException(
			string message);

		#endregion
	}
}
