using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Immutable snapshot of a flow pipeline DAG. Produced by
	/// <see cref="Builders.FlowGraphBuilder{TOperation}.Build"/>.
	/// </summary>
	internal class FlowGraph<TOperation>
		: IFlowGraph<TOperation>
	{
		private readonly FrozenFlowNode<TOperation> pipelineStart;
		private readonly FrozenFlowNode<TOperation> pipelineFinish;
		private readonly IReadOnlyList<IFlowNode<TOperation>> allNodes;
		private readonly IReadOnlyList<string> stageNames;
		private readonly IReadOnlyDictionary<string, FrozenFlowNode<TOperation>> stageStarts;
		private readonly IReadOnlyDictionary<string, FrozenFlowNode<TOperation>> stageFinishes;
		private readonly IReadOnlyDictionary<Guid, FrozenFlowNode<TOperation>> nodesById;

		public FlowGraph(
			FrozenFlowNode<TOperation> pipelineStart,
			FrozenFlowNode<TOperation> pipelineFinish,
			IReadOnlyList<IFlowNode<TOperation>> allNodes,
			IReadOnlyList<string> stageNames,
			IReadOnlyDictionary<string, FrozenFlowNode<TOperation>> stageStarts,
			IReadOnlyDictionary<string, FrozenFlowNode<TOperation>> stageFinishes,
			IReadOnlyDictionary<Guid, FrozenFlowNode<TOperation>> nodesById)
		{
			this.pipelineStart = pipelineStart;
			this.pipelineFinish = pipelineFinish;
			this.allNodes = allNodes;
			this.stageNames = stageNames;
			this.stageStarts = stageStarts;
			this.stageFinishes = stageFinishes;
			this.nodesById = nodesById;
		}

		public IStageBoundaryNode<TOperation> PipelineStart => pipelineStart;
		public IStageBoundaryNode<TOperation> PipelineFinish => pipelineFinish;
		public IReadOnlyList<IFlowNode<TOperation>> AllNodes => allNodes;
		public IReadOnlyList<string> StageNames => stageNames;
		public int NodeCount => allNodes.Count;

		public bool TryGetStageStart(
			string stageId,
			out IStageBoundaryNode<TOperation> node)
		{
			if (stageStarts.TryGetValue(stageId, out var found))
			{
				node = found;
				return true;
			}

			node = null;
			return false;
		}

		public bool TryGetStageFinish(
			string stageId,
			out IStageBoundaryNode<TOperation> node)
		{
			if (stageFinishes.TryGetValue(stageId, out var found))
			{
				node = found;
				return true;
			}

			node = null;
			return false;
		}

		public bool TryGetNode(Guid nodeId, out IFlowNode<TOperation> node)
		{
			if (nodesById.TryGetValue(nodeId, out var found))
			{
				node = found;
				return true;
			}

			node = null;
			return false;
		}
	}
}
