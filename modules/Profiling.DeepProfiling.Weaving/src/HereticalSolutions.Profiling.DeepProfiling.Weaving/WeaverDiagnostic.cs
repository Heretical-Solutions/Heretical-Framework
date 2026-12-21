using System;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Severity of a diagnostic produced by the weaver.
	/// </summary>
	public enum WeaverDiagnosticSeverity
	{
		Info,
		Warning,
		Error,
	}

	/// <summary>
	/// A single message produced while weaving. Hosts translate these into
	/// whatever their build system understands (Unity diagnostics, MSBuild
	/// warnings, console output).
	/// </summary>
	public sealed class WeaverDiagnostic
	{
		/// <summary>
		/// Creates a diagnostic.
		/// </summary>
		public WeaverDiagnostic(
			WeaverDiagnosticSeverity severity,
			string message)
		{
			Severity = severity;
			Message = message ?? string.Empty;
		}

		/// <summary>
		/// Severity of the message.
		/// </summary>
		public WeaverDiagnosticSeverity Severity { get; }

		/// <summary>
		/// Human readable message.
		/// </summary>
		public string Message { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"[{Severity}] {Message}";
		}
	}
}
