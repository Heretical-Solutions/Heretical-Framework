using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline.Persistence
{
	/// <summary>
	/// Serializes and deserializes <see cref="IFlowGraph{TOperation}"/>
	/// instances to/from <see cref="FlowGraphDTO"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only the graph structure (nodes, edges, stages) is serialized.
	/// Operation payloads are not serializable — they are re-bound by the
	/// consumer via the <c>operationRebinder</c> callback during
	/// deserialization.
	/// </para>
	/// <para>
	/// The rebinder maps <see cref="FlowNodeDTO.OperationHint"/> strings
	/// back to the operation payload instances carried by the graph nodes.
	/// The hint is set during serialization via the <c>operationHintProvider</c>
	/// callback.
	/// </para>
	/// </remarks>
	public static class FlowGraphSerializer
	{
		/// <summary>
		/// Serializes a flow graph to a DTO.
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <param name="graph">The graph to serialize.</param>
		/// <param name="operationHintProvider">
		/// Maps a node's operation to a string hint for later rebinding.
		/// Return null for stage boundary nodes.
		/// </param>
		/// <returns>A serializable DTO representing the graph structure.</returns>
		public static FlowGraphDTO Serialize<TOperation>(
			IFlowGraph<TOperation> graph,
			Func<IFlowNode<TOperation>, string> operationHintProvider)
		{
			if (graph == null)
				throw new ArgumentNullException(nameof(graph));

			var nodes = new List<FlowNodeDTO>(graph.NodeCount);
			var edges = new List<FlowEdgeDTO>();

			foreach (var node in graph.AllNodes)
			{
				// Check if this is a stage boundary node by checking if it
				// implements IStageBoundaryNode AND has a non-null Stage.
				// FrozenFlowNode implements both interfaces, so we need to
				// check the Stage property to distinguish.
				var isStageBoundary = node is IStageBoundaryNode<TOperation> stageNode
					&& !string.IsNullOrEmpty(stageNode.Stage);

				var nodeDTO = new FlowNodeDTO
				{
					Id = node.Id.ToString("N"),
					StageId = isStageBoundary
						? ((IStageBoundaryNode<TOperation>)node).Stage
						: null,
					IsStageBoundary = isStageBoundary,
					IsStageStart = isStageBoundary
						&& ((IStageBoundaryNode<TOperation>)node).IsStart,
					OperationHint = isStageBoundary
						? null
						: operationHintProvider?.Invoke(node)
				};

				nodes.Add(nodeDTO);

				// Serialize sequential edges.
				foreach (var next in node.SequentialNext)
				{
					edges.Add(new FlowEdgeDTO
					{
						FromId = node.Id.ToString("N"),
						ToId = next.Id.ToString("N"),
						IsParallel = false
					});
				}

				// Serialize parallel edges.
				foreach (var next in node.ParallelNext)
				{
					edges.Add(new FlowEdgeDTO
					{
						FromId = node.Id.ToString("N"),
						ToId = next.Id.ToString("N"),
						IsParallel = true
					});
				}
			}

			return new FlowGraphDTO
			{
				Nodes = nodes.ToArray(),
				Edges = edges.ToArray(),
				StageNames = new List<string>(graph.StageNames).ToArray(),
				PipelineStartId = graph.PipelineStart.Id.ToString("N"),
				PipelineFinishId = graph.PipelineFinish.Id.ToString("N")
			};
		}

		/// <summary>
		/// Deserializes a DTO back into a flow graph.
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <param name="dto">The DTO to deserialize.</param>
		/// <param name="operationRebinder">
		/// Maps a <see cref="FlowNodeDTO.OperationHint"/> string back to a
		/// <typeparamref name="TOperation"/> instance. Called for each
		/// non-stage-boundary node. Return default for stage boundary nodes.
		/// </param>
		/// <returns>
		/// A new immutable <see cref="IFlowGraph{TOperation}"/> with the
		/// same structure as the original.
		/// </returns>
		public static IFlowGraph<TOperation> Deserialize<TOperation>(
			FlowGraphDTO dto,
			Func<string, TOperation> operationRebinder)
		{
			if (dto == null)
				throw new ArgumentNullException(nameof(dto));

			if (operationRebinder == null)
				throw new ArgumentNullException(nameof(operationRebinder));

			// Build a new graph using the builder.
			var builder = new Builders.FlowGraphBuilder<TOperation>();

			// First pass: create all nodes and build the ID mapping.
			var nodeIdMap = new Dictionary<string, Guid>();
			var nodeDTOMap = new Dictionary<string, FlowNodeDTO>();

			foreach (var nodeDTO in dto.Nodes)
			{
				nodeDTOMap[nodeDTO.Id] = nodeDTO;
			}

			// Add stages in order.
			foreach (var stageName in dto.StageNames)
			{
				builder.AddStage(stageName);
			}

			// Build the graph to get the frozen node IDs.
			// We need to map the DTO node IDs to the builder's internal nodes.
			// Since the builder creates new GUIDs, we need to rebuild the
			// graph structure using the builder's API.

			// For a faithful round-trip, we need to reconstruct the graph
			// using the builder's insertion API. This requires knowing the
			// insertion order and cursor positions, which is not preserved
			// in the DTO. Instead, we use a lower-level approach: build
			// the graph directly from the DTO structure.

			return DeserializeDirect(dto, operationRebinder);
		}

		/// <summary>
		/// Deserializes a DTO directly into a frozen graph without using
		/// the builder. This preserves the exact node IDs and edge structure
		/// from the DTO.
		/// </summary>
		private static IFlowGraph<TOperation> DeserializeDirect<TOperation>(
			FlowGraphDTO dto,
			Func<string, TOperation> operationRebinder)
		{
			// Create mutable nodes from DTOs.
			var mutableNodes = new Dictionary<string, MutableFlowNode<TOperation>>();

			foreach (var nodeDTO in dto.Nodes)
			{
				var node = new MutableFlowNode<TOperation>
				{
					Id = Guid.Parse(nodeDTO.Id),
					Stage = nodeDTO.StageId,
					IsStageBoundary = nodeDTO.IsStageBoundary,
					IsStageStart = nodeDTO.IsStageStart,
					Operation = nodeDTO.IsStageBoundary
						? default
						: operationRebinder(nodeDTO.OperationHint)
				};

				mutableNodes[nodeDTO.Id] = node;
			}

			// Wire edges.
			foreach (var edgeDTO in dto.Edges)
			{
				var from = mutableNodes[edgeDTO.FromId];
				var to = mutableNodes[edgeDTO.ToId];

				if (edgeDTO.IsParallel)
				{
					from.ParallelNext.Add(to);
					to.ParallelPrevious.Add(from);
				}
				else
				{
					from.SequentialNext.Add(to);
					to.SequentialPrevious.Add(from);
				}
			}

			// Freeze the graph.
			var allNodes = new List<MutableFlowNode<TOperation>>(mutableNodes.Values);

			var nodeMap =
				new Dictionary<MutableFlowNode<TOperation>, FrozenFlowNode<TOperation>>(
					allNodes.Count);

			// Pass 1: create shells.
			foreach (var mutable in allNodes)
			{
				nodeMap[mutable] = new FrozenFlowNode<TOperation>(mutable);
			}

			// Pass 2: resolve edges.
			foreach (var kvp in nodeMap)
			{
				kvp.Value.ResolveEdges(nodeMap);
			}

			// Build lookup structures.
			var frozenAllNodes = new List<IFlowNode<TOperation>>(allNodes.Count);
			var frozenStageStarts =
				new Dictionary<string, FrozenFlowNode<TOperation>>();
			var frozenStageFinishes =
				new Dictionary<string, FrozenFlowNode<TOperation>>();
			var frozenNodesById =
				new Dictionary<Guid, FrozenFlowNode<TOperation>>();

			foreach (var kvp in nodeMap)
			{
				var frozen = kvp.Value;
				frozenAllNodes.Add(frozen);
				frozenNodesById[frozen.Id] = frozen;

				if (!string.IsNullOrEmpty(frozen.Stage)
					&& frozen.Stage != "__PipelineStart"
					&& frozen.Stage != "__PipelineFinish")
				{
					if (frozen.IsStart)
						frozenStageStarts[frozen.Stage] = frozen;
					else
						frozenStageFinishes[frozen.Stage] = frozen;
				}
			}

			var pipelineStart = nodeMap[mutableNodes[dto.PipelineStartId]];
			var pipelineFinish = nodeMap[mutableNodes[dto.PipelineFinishId]];

			return new FlowGraph<TOperation>(
				pipelineStart,
				pipelineFinish,
				frozenAllNodes,
				new List<string>(dto.StageNames),
				frozenStageStarts,
				frozenStageFinishes,
				frozenNodesById);
		}
	}
}
