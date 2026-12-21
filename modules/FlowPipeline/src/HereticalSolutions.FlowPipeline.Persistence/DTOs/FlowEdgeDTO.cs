using System;

namespace HereticalSolutions.FlowPipeline.Persistence
{
	/// <summary>
	/// Serializable DTO for a directed edge between two nodes.
	/// </summary>
	[Serializable]
	public sealed class FlowEdgeDTO
	{
		/// <summary>
		/// The source node's ID (Guid.ToString("N")).
		/// </summary>
		public string FromId;

		/// <summary>
		/// The target node's ID (Guid.ToString("N")).
		/// </summary>
		public string ToId;

		/// <summary>
		/// Whether this is a parallel edge (fork/join) or a sequential edge.
		/// </summary>
		public bool IsParallel;
	}
}
