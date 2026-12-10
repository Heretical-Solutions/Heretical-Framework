using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Core logging interface.
	/// Simple path: logger.Log("message")
	/// Advanced path: logger.Prepare(source, severity).AddStackTrace().Log("message").
	/// </summary>
	public interface ILogger
	{
		#region Simple API

		void Log(
			string message);

		void LogWarning(
			string message);

		void LogError(
			string message);

		string FormatException(
			string message);

		#endregion

		#region Prepare API (fluent chain with early return)

		/// <summary>
		/// Begins a log statement with default severity (INFO).
		/// Returns NullLogStatement if logging is globally disabled.
		/// </summary>
		/// <returns></returns>
		ILogStatement Prepare();

		/// <summary>
		/// Begins a log statement with the given source type.
		/// Returns NullLogStatement if this source is filtered out by settings.
		/// The severity check happens here — if the source's minimum severity
		/// is higher than default, this returns NullLogStatement immediately.
		/// </summary>
		/// <returns></returns>
		ILogStatement Prepare(
			Type sourceType);

		/// <summary>
		/// Begins a log statement with the given source type (generic version).
		/// Returns NullLogStatement if this source is filtered out by settings.
		/// </summary>
		/// <returns></returns>
		ILogStatement Prepare<TSource>();

		/// <summary>
		/// Begins a log statement with explicit source and severity.
		/// Returns NullLogStatement if severity is below the minimum for this source.
		/// This is where the "early return" happens — if filtered, the caller's
		/// string interpolation / argument construction can be avoided entirely:
		///   var stmt = logger.Prepare(GetType(), ESeverity.VERBOSE);
		///   if (!stmt.IsActive) return; // or just call stmt.Log() — it's a no-op
		///   stmt.Log($"Expensive computation: {ComputeDebugInfo()}").
		/// </summary>
		/// <returns></returns>
		ILogStatement Prepare(
			Type sourceType,
			ESeverity severity);

		/// <summary>
		/// Generic version of Prepare with explicit severity.
		/// </summary>
		/// <returns></returns>
		ILogStatement Prepare<TSource>(
			ESeverity severity);

		#endregion
	}
}
