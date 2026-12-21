using System;

namespace HereticalSolutions.FlowPipeline.Persistence
{
	/// <summary>
	/// Serializable DTO for an entire flow pipeline graph.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The graph structure (nodes, edges, stages) is fully serialized.
	/// Operation payloads are NOT serialized — they are re-bound by the
	/// consumer after deserialization via the <see cref="FlowNodeDTO.OperationHint"/>
	/// field.
	/// </para>
	/// <para>
	/// Round-trip: <see cref="FlowGraphSerializer.Serialize"/> → DTO →
	/// <see cref="FlowGraphSerializer.Deserialize{TOperation}"/> with an
	/// operation rebinder callback.
	/// </para>
	/// </remarks>
	[Serializable]
	public sealed class FlowGraphDTO
	{
		/// <summary>
		/// All nodes in the graph.
		/// </summary>
		public FlowNodeDTO[] Nodes;

		/// <summary>
		/// All edges in the graph (both sequential and parallel).
		/// </summary>
		public FlowEdgeDTO[] Edges;

		/// <summary>
		/// All stage names in insertion order.
		/// </summary>
		public string[] StageNames;

		/// <summary>
		/// The pipeline start boundary node ID.
		/// </summary>
		public string PipelineStartId;

		/// <summary>
		/// The pipeline finish boundary node ID.
		/// </summary>
		public string PipelineFinishId;
	}
}
