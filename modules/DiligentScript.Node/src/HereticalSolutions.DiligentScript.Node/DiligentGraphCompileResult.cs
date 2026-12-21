namespace HereticalSolutions.DiligentScript.Node
{
	/// <summary>
	/// One graph compile diagnostic (node-scoped where possible).
	/// </summary>
	public readonly struct DiligentGraphError
	{
		public DiligentGraphError(string message, string nodeId = null)
		{
			Message = message;

			NodeId = nodeId;
		}

		public readonly string Message;

		public readonly string NodeId;

		public override string ToString()
			=> NodeId != null ? $"[{NodeId}] {Message}" : Message;
	}

	/// <summary>
	/// Result of compiling a <see cref="DiligentGraphDocument"/>.
	/// </summary>
	public sealed class DiligentGraphCompileResult
	{
		public bool Success;

		public DiligentScript.DiligentProgram Program;

		public DiligentGraphError[] Errors = new DiligentGraphError[0];

		public string Listing;
	}
}
