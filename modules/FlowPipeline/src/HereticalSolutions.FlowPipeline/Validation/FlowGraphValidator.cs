using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Validates a built <see cref="IFlowGraph{TOperation}"/> for structural
	/// correctness: DAG check, reachability, start-to-finish connectivity,
	/// and orphaned parallel branches.
	/// </summary>
	internal class FlowGraphValidator<TOperation>
		: IFlowGraphValidator<TOperation>
	{
		public IReadOnlyList<FlowValidationError> Validate(
			IFlowGraph<TOperation> graph)
		{
			var errors = new List<FlowValidationError>();

			ValidateDAG(graph, errors);
			ValidateReachability(graph, errors);
			ValidateStartToFinish(graph, errors);
			ValidateNoOrphanedBranches(graph, errors);

			return errors;
		}

		private void ValidateDAG(
			IFlowGraph<TOperation> graph,
			List<FlowValidationError> errors)
		{
			var permanentMarks = new HashSet<Guid>();
			var temporaryMarks = new HashSet<Guid>();

			foreach (var node in graph.AllNodes)
			{
				if (!permanentMarks.Contains(node.Id))
				{
					if (!VisitDepthFirst(node, permanentMarks, temporaryMarks, graph))
					{
						errors.Add(new FlowValidationError(
							$"Cycle detected involving node {node.Id}",
							EFlowValidationSeverity.ERROR,
							new List<Guid> { node.Id }));
					}
				}
			}
		}

		private bool VisitDepthFirst(
			IFlowNode<TOperation> node,
			HashSet<Guid> permanentMarks,
			HashSet<Guid> temporaryMarks,
			IFlowGraph<TOperation> graph)
		{
			if (permanentMarks.Contains(node.Id))
				return true;

			if (temporaryMarks.Contains(node.Id))
				return false; // Cycle detected.

			temporaryMarks.Add(node.Id);

			// Visit all successors (sequential + parallel).
			foreach (var next in node.SequentialNext)
			{
				if (!VisitDepthFirst(next, permanentMarks, temporaryMarks, graph))
					return false;
			}

			foreach (var next in node.ParallelNext)
			{
				if (!VisitDepthFirst(next, permanentMarks, temporaryMarks, graph))
					return false;
			}

			temporaryMarks.Remove(node.Id);
			permanentMarks.Add(node.Id);

			return true;
		}

		private void ValidateReachability(
			IFlowGraph<TOperation> graph,
			List<FlowValidationError> errors)
		{
			var reachable = new HashSet<Guid>();
			var queue = new Queue<IFlowNode<TOperation>>();

			queue.Enqueue(graph.PipelineStart);
			reachable.Add(graph.PipelineStart.Id);

			while (queue.Count > 0)
			{
				var current = queue.Dequeue();

				foreach (var next in current.SequentialNext)
				{
					if (reachable.Add(next.Id))
						queue.Enqueue(next);
				}

				foreach (var next in current.ParallelNext)
				{
					if (reachable.Add(next.Id))
						queue.Enqueue(next);
				}
			}

			foreach (var node in graph.AllNodes)
			{
				if (!reachable.Contains(node.Id))
				{
					errors.Add(new FlowValidationError(
						$"Node {node.Id} is not reachable from the pipeline start",
						EFlowValidationSeverity.ERROR,
						new List<Guid> { node.Id }));
				}
			}
		}

		private void ValidateStartToFinish(
			IFlowGraph<TOperation> graph,
			List<FlowValidationError> errors)
		{
			// BFS from start to finish via sequential edges only.
			var visited = new HashSet<Guid>();
			var queue = new Queue<IFlowNode<TOperation>>();

			queue.Enqueue(graph.PipelineStart);
			visited.Add(graph.PipelineStart.Id);

			bool foundFinish = false;

			while (queue.Count > 0)
			{
				var current = queue.Dequeue();

				if (current.Id == graph.PipelineFinish.Id)
				{
					foundFinish = true;
					break;
				}

				foreach (var next in current.SequentialNext)
				{
					if (visited.Add(next.Id))
						queue.Enqueue(next);
				}

				foreach (var next in current.ParallelNext)
				{
					if (visited.Add(next.Id))
						queue.Enqueue(next);
				}
			}

			if (!foundFinish)
			{
				errors.Add(new FlowValidationError(
					"No path from pipeline start to pipeline finish",
					EFlowValidationSeverity.ERROR,
					new List<Guid>
					{
						graph.PipelineStart.Id,
						graph.PipelineFinish.Id
					}));
			}
		}

		private void ValidateNoOrphanedBranches(
			IFlowGraph<TOperation> graph,
			List<FlowValidationError> errors)
		{
			foreach (var node in graph.AllNodes)
			{
				// A node with parallel predecessors should eventually
				// reach the pipeline finish.
				if (node.ParallelPrevious.Count > 0)
				{
					// Check that this node has a path to finish.
					if (!HasPathToFinish(node, graph))
					{
						errors.Add(new FlowValidationError(
							$"Parallel branch node {node.Id} has no path to pipeline finish (orphaned branch)",
							EFlowValidationSeverity.ERROR,
							new List<Guid> { node.Id }));
					}
				}
			}
		}

		private bool HasPathToFinish(
			IFlowNode<TOperation> node,
			IFlowGraph<TOperation> graph)
		{
			var visited = new HashSet<Guid>();
			var queue = new Queue<IFlowNode<TOperation>>();

			queue.Enqueue(node);
			visited.Add(node.Id);

			while (queue.Count > 0)
			{
				var current = queue.Dequeue();

				if (current.Id == graph.PipelineFinish.Id)
					return true;

				foreach (var next in current.SequentialNext)
				{
					if (visited.Add(next.Id))
						queue.Enqueue(next);
				}

				foreach (var next in current.ParallelNext)
				{
					if (visited.Add(next.Id))
						queue.Enqueue(next);
				}
			}

			return false;
		}
	}
}
