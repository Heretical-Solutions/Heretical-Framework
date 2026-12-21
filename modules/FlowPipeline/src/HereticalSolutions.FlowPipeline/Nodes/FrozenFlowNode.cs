using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Read-only wrapper around a <see cref="MutableFlowNode{TOperation}"/>,
	/// exposed on the frozen graph. Also serves as stage boundary node when
	/// the underlying node is a stage boundary.
	/// </summary>
	internal class FrozenFlowNode<TOperation>
		: IFlowNode<TOperation>,
		  IStageBoundaryNode<TOperation>
	{
		private readonly MutableFlowNode<TOperation> inner;

		// Edge lists are populated in a second pass after all nodes are created.
		private IReadOnlyList<IFlowNode<TOperation>> sequentialNext;
		private IReadOnlyList<IFlowNode<TOperation>> sequentialPrevious;
		private IReadOnlyList<IFlowNode<TOperation>> parallelNext;
		private IReadOnlyList<IFlowNode<TOperation>> parallelPrevious;

		/// <summary>
		/// Creates a frozen node shell. Edges are NOT resolved yet —
		/// call <see cref="ResolveEdges"/> after all nodes are created.
		/// </summary>
		public FrozenFlowNode(MutableFlowNode<TOperation> inner)
		{
			this.inner = inner;

			sequentialNext = Array.Empty<IFlowNode<TOperation>>();
			sequentialPrevious = Array.Empty<IFlowNode<TOperation>>();
			parallelNext = Array.Empty<IFlowNode<TOperation>>();
			parallelPrevious = Array.Empty<IFlowNode<TOperation>>();
		}

		/// <summary>
		/// Resolves edge references using the fully populated node map.
		/// Must be called after all frozen nodes are created.
		/// </summary>
		public void ResolveEdges(
			IReadOnlyDictionary<MutableFlowNode<TOperation>, FrozenFlowNode<TOperation>> nodeMap)
		{
			sequentialNext = FreezeEdges(inner.SequentialNext, nodeMap);
			sequentialPrevious = FreezeEdges(inner.SequentialPrevious, nodeMap);
			parallelNext = FreezeEdges(inner.ParallelNext, nodeMap);
			parallelPrevious = FreezeEdges(inner.ParallelPrevious, nodeMap);
		}

		public Guid Id => inner.Id;
		public TOperation Operation => inner.Operation;
		public string Stage => inner.Stage;
		public bool IsStart => inner.IsStageStart;

		public IReadOnlyList<IFlowNode<TOperation>> SequentialNext => sequentialNext;
		public IReadOnlyList<IFlowNode<TOperation>> SequentialPrevious => sequentialPrevious;
		public IReadOnlyList<IFlowNode<TOperation>> ParallelNext => parallelNext;
		public IReadOnlyList<IFlowNode<TOperation>> ParallelPrevious => parallelPrevious;

		private static IReadOnlyList<IFlowNode<TOperation>> FreezeEdges(
			List<MutableFlowNode<TOperation>> edges,
			IReadOnlyDictionary<MutableFlowNode<TOperation>, FrozenFlowNode<TOperation>> nodeMap)
		{
			if (edges.Count == 0)
				return Array.Empty<IFlowNode<TOperation>>();

			var frozen = new IFlowNode<TOperation>[edges.Count];

			for (int i = 0; i < edges.Count; i++)
				frozen[i] = nodeMap[edges[i]];

			return frozen;
		}
	}
}
