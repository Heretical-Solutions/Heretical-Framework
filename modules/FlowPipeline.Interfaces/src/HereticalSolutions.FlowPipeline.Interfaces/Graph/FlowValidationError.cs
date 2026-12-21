using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// A single validation error found by
	/// <see cref="IFlowGraphValidator{TOperation}"/>.
	/// </summary>
	public readonly struct FlowValidationError
	{
		/// <summary>
		/// Human-readable description of the validation failure.
		/// </summary>
		public string Message { get; }

		/// <summary>
		/// Severity of the validation failure.
		/// </summary>
		public EFlowValidationSeverity Severity { get; }

		/// <summary>
		/// IDs of the node(s) involved in the validation failure.
		/// </summary>
		public IReadOnlyList<Guid> NodeIds { get; }

		/// <summary>
		/// Creates a new validation error.
		/// </summary>
		public FlowValidationError(
			string message,
			EFlowValidationSeverity severity,
			IReadOnlyList<Guid> nodeIds)
		{
			Message = message;
			Severity = severity;
			NodeIds = nodeIds;
		}
	}
}
