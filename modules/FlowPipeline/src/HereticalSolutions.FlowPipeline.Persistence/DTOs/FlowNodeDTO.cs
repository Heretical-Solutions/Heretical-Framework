using System;

namespace HereticalSolutions.FlowPipeline.Persistence
{
	/// <summary>
	/// Serializable DTO for a single node in a flow pipeline graph.
	/// </summary>
	/// <remarks>
	/// The <see cref="OperationHint"/> is a consumer-defined string key used
	/// to re-associate the operation payload after deserialization. The
	/// pipeline graph structure (nodes, edges, stages) is serialized; the
	/// operation delegates are not (they are not serializable).
	/// </remarks>
	[Serializable]
	public sealed class FlowNodeDTO
	{
		/// <summary>
		/// The node's unique identifier (Guid.ToString("N")).
		/// </summary>
		public string Id;

		/// <summary>
		/// The stage identifier this node belongs to, or null for non-stage nodes.
		/// </summary>
		public string StageId;

		/// <summary>
		/// Whether this is a stage boundary node.
		/// </summary>
		public bool IsStageBoundary;

		/// <summary>
		/// Whether this is a stage start boundary (true) or finish boundary (false).
		/// Only meaningful when <see cref="IsStageBoundary"/> is true.
		/// </summary>
		public bool IsStageStart;

		/// <summary>
		/// Consumer-defined key for re-associating the operation payload.
		/// Null for stage boundary nodes (which carry no operation).
		/// </summary>
		public string OperationHint;
	}
}
