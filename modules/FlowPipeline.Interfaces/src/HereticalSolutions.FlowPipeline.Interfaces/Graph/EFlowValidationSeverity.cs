namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Severity level of a <see cref="FlowValidationError"/>.
	/// </summary>
	public enum EFlowValidationSeverity
	{
		/// <summary>
		/// A non-fatal issue that may indicate a design problem but does not
		/// prevent compilation.
		/// </summary>
		WARNING,

		/// <summary>
		/// A fatal issue that prevents compilation. The graph is structurally
		/// invalid.
		/// </summary>
		ERROR
	}
}
