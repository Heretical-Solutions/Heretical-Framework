using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// A read-only, immutable snapshot of a flow pipeline DAG, produced by
	/// <see cref="IFlowGraphBuilder{TOperation}.Build"/>.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in this graph.
	/// </typeparam>
	/// <remarks>
	/// The graph is frozen after construction — no nodes or edges can be added,
	/// removed, or modified. To change the graph, modify the builder and call
	/// <see cref="IFlowGraphBuilder{TOperation}.Build"/> again to produce a new
	/// snapshot.
	/// <para>
	/// The graph is safe for concurrent reads. Compilation and execution
	/// consume the graph without modifying it.
	/// </para>
	/// </remarks>
	public interface IFlowGraph<TOperation>
	{
		/// <summary>
		/// The pipeline entry point (start boundary of the implicit
		/// pipeline-level stage).
		/// </summary>
		/// <remarks>
		/// Always present. Every node in the graph is reachable from this node.
		/// </remarks>
		IStageBoundaryNode<TOperation> PipelineStart { get; }

		/// <summary>
		/// The pipeline exit point (finish boundary of the implicit
		/// pipeline-level stage).
		/// </summary>
		/// <remarks>
		/// Always present. There is a valid sequential path from
		/// <see cref="PipelineStart"/> to this node.
		/// </remarks>
		IStageBoundaryNode<TOperation> PipelineFinish { get; }

		/// <summary>
		/// Every node in the graph, in no particular order.
		/// </summary>
		IReadOnlyList<IFlowNode<TOperation>> AllNodes { get; }

		/// <summary>
		/// All stage names declared in this graph (not including the implicit
		/// pipeline start/finish).
		/// </summary>
		IReadOnlyList<string> StageNames { get; }

		/// <summary>
		/// Total number of nodes in the graph.
		/// </summary>
		/// <remarks>
		/// Used as the denominator for progress reporting
		/// (<c>completedNodes / NodeCount</c>).
		/// </remarks>
		int NodeCount { get; }

		/// <summary>
		/// Looks up the start boundary node of a stage by its identifier.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <param name="node">The start boundary node, if found.</param>
		/// <returns><c>true</c> if the stage exists.</returns>
		bool TryGetStageStart(
			string stageId,
			out IStageBoundaryNode<TOperation> node);

		/// <summary>
		/// Looks up the finish boundary node of a stage by its identifier.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <param name="node">The finish boundary node, if found.</param>
		/// <returns><c>true</c> if the stage exists.</returns>
		bool TryGetStageFinish(
			string stageId,
			out IStageBoundaryNode<TOperation> node);

		/// <summary>
		/// Looks up a node by its unique identifier.
		/// </summary>
		/// <param name="nodeId">The node's <see cref="IFlowNode{TOperation}.Id"/>.</param>
		/// <param name="node">The node, if found.</param>
		/// <returns><c>true</c> if the node exists in this graph.</returns>
		bool TryGetNode(Guid nodeId, out IFlowNode<TOperation> node);
	}
}
