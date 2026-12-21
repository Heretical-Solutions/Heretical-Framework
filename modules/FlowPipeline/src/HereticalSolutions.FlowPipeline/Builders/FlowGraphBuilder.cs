using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline.Builders
{
	/// <summary>
	/// Mutable construction API for a flow pipeline graph. Fluent,
	/// stage-centric. Uses a cursor model: position the cursor, then insert
	/// operations at the cursor.
	/// </summary>
	internal class FlowGraphBuilder<TOperation>
		: IFlowGraphBuilder<TOperation>
	{
		private const string PIPELINE_START_STAGE = "__PipelineStart";
		private const string PIPELINE_FINISH_STAGE = "__PipelineFinish";

		// All nodes in insertion order.
		private readonly List<MutableFlowNode<TOperation>> allNodes =
			new List<MutableFlowNode<TOperation>>();

		// Stage boundary lookup: stageId -> (start, finish).
		private readonly Dictionary<string, MutableFlowNode<TOperation>> stageStarts =
			new Dictionary<string, MutableFlowNode<TOperation>>();

		private readonly Dictionary<string, MutableFlowNode<TOperation>> stageFinishes =
			new Dictionary<string, MutableFlowNode<TOperation>>();

		// Node lookup by ID.
		private readonly Dictionary<Guid, MutableFlowNode<TOperation>> nodesById =
			new Dictionary<Guid, MutableFlowNode<TOperation>>();

		// Stage names in insertion order.
		private readonly List<string> stageNames =
			new List<string>();

		// Pipeline boundary nodes.
		private readonly MutableFlowNode<TOperation> pipelineStart;
		private readonly MutableFlowNode<TOperation> pipelineFinish;

		// Cursor state.
		private MutableFlowNode<TOperation> cursorPredecessor;
		private MutableFlowNode<TOperation> cursorSuccessor;

		// Open parallel branches awaiting Join().
		private readonly List<MutableFlowNode<TOperation>> openBranches =
			new List<MutableFlowNode<TOperation>>();

		public FlowGraphBuilder()
		{
			pipelineStart = CreateStageBoundaryNode(
				PIPELINE_START_STAGE, isStart: true);

			pipelineFinish = CreateStageBoundaryNode(
				PIPELINE_FINISH_STAGE, isStart: false);

			// Link start -> finish directly.
			pipelineStart.SequentialNext.Add(pipelineFinish);
			pipelineFinish.SequentialPrevious.Add(pipelineStart);

			// Initial cursor: after pipeline start.
			cursorPredecessor = pipelineStart;
			cursorSuccessor = pipelineFinish;
		}

		#region Stage management

		public IFlowGraphBuilder<TOperation> AddStage(string stageId)
		{
			ValidateStageId(stageId);
			EnsureStageDoesNotExist(stageId);

			// Append before pipeline finish.
			InsertStageBetween(stageId, FindLastNodeBefore(pipelineFinish), pipelineFinish);

			return this;
		}

		public IFlowGraphBuilder<TOperation> AddStageAfter(
			string stageId,
			string predecessorStageId)
		{
			ValidateStageId(stageId);
			EnsureStageDoesNotExist(stageId);
			EnsureStageExists(predecessorStageId);

			var predFinish = stageFinishes[predecessorStageId];

			// Find the node after the predecessor stage's finish.
			var nextNode = predFinish.SequentialNext.Count > 0
				? predFinish.SequentialNext[0]
				: pipelineFinish;

			InsertStageBetween(stageId, predFinish, nextNode);

			return this;
		}

		public IFlowGraphBuilder<TOperation> AddStageBefore(
			string stageId,
			string successorStageId)
		{
			ValidateStageId(stageId);
			EnsureStageDoesNotExist(stageId);
			EnsureStageExists(successorStageId);

			var succStart = stageStarts[successorStageId];

			// Find the node before the successor stage's start.
			var prevNode = succStart.SequentialPrevious.Count > 0
				? succStart.SequentialPrevious[0]
				: pipelineStart;

			InsertStageBetween(stageId, prevNode, succStart);

			return this;
		}

		public bool HasStage(string stageId)
		{
			return stageStarts.ContainsKey(stageId);
		}

		#endregion

		#region Cursor positioning (stage-centric)

		public IFlowGraphBuilder<TOperation> AtStageStart(string stageId)
		{
			EnsureStageExists(stageId);

			var start = stageStarts[stageId];

			// Cursor: after the stage start boundary.
			cursorPredecessor = start;
			cursorSuccessor = start.SequentialNext.Count > 0
				? start.SequentialNext[0]
				: null;

			return this;
		}

		public IFlowGraphBuilder<TOperation> AtStageEnd(string stageId)
		{
			EnsureStageExists(stageId);

			var finish = stageFinishes[stageId];

			// Cursor: before the stage finish boundary.
			cursorPredecessor = finish.SequentialPrevious.Count > 0
				? finish.SequentialPrevious[0]
				: null;
			cursorSuccessor = finish;

			return this;
		}

		public IFlowGraphBuilder<TOperation> BeforeStage(string stageId)
		{
			EnsureStageExists(stageId);

			var start = stageStarts[stageId];

			// Cursor: before the stage start boundary.
			cursorPredecessor = start.SequentialPrevious.Count > 0
				? start.SequentialPrevious[0]
				: null;
			cursorSuccessor = start;

			return this;
		}

		public IFlowGraphBuilder<TOperation> AfterStage(string stageId)
		{
			EnsureStageExists(stageId);

			var finish = stageFinishes[stageId];

			// Cursor: after the stage finish boundary.
			cursorPredecessor = finish;
			cursorSuccessor = finish.SequentialNext.Count > 0
				? finish.SequentialNext[0]
				: null;

			return this;
		}

		public IFlowGraphBuilder<TOperation> AtPipelineStart()
		{
			cursorPredecessor = pipelineStart;
			cursorSuccessor = pipelineStart.SequentialNext.Count > 0
				? pipelineStart.SequentialNext[0]
				: pipelineFinish;

			return this;
		}

		public IFlowGraphBuilder<TOperation> AtPipelineEnd()
		{
			cursorPredecessor = pipelineFinish.SequentialPrevious.Count > 0
				? pipelineFinish.SequentialPrevious[0]
				: pipelineStart;
			cursorSuccessor = pipelineFinish;

			return this;
		}

		#endregion

		#region Cursor positioning (node-centric)

		public IFlowGraphBuilder<TOperation> AfterNode(Guid nodeId)
		{
			EnsureNodeExists(nodeId);

			var node = nodesById[nodeId];

			cursorPredecessor = node;
			cursorSuccessor = node.SequentialNext.Count > 0
				? node.SequentialNext[0]
				: null;

			return this;
		}

		public IFlowGraphBuilder<TOperation> BeforeNode(Guid nodeId)
		{
			EnsureNodeExists(nodeId);

			var node = nodesById[nodeId];

			cursorPredecessor = node.SequentialPrevious.Count > 0
				? node.SequentialPrevious[0]
				: null;
			cursorSuccessor = node;

			return this;
		}

		#endregion

		#region Operation insertion (at cursor)

		public IFlowGraphBuilder<TOperation> Add(TOperation operation)
		{
			var node = CreateOperationNode(operation);

			InsertSequentialBetween(cursorPredecessor, node, cursorSuccessor);

			// Advance cursor: the new node becomes the predecessor.
			cursorPredecessor = node;

			return this;
		}

		public IFlowGraphBuilder<TOperation> AddParallel(
			params TOperation[] operations)
		{
			if (operations == null || operations.Length == 0)
				throw new ArgumentException(
					"At least one operation is required for parallel insertion.",
					nameof(operations));

			// Remember the fork point.
			var forkPoint = cursorPredecessor;

			openBranches.Clear();

			foreach (var op in operations)
			{
				var branchNode = CreateOperationNode(op);

				// Parallel edge: forkPoint -> branchNode.
				forkPoint.ParallelNext.Add(branchNode);
				branchNode.ParallelPrevious.Add(forkPoint);

				// Track this branch for Join().
				openBranches.Add(branchNode);
			}

			// The cursor stays at the fork point — Join() will advance it.
			return this;
		}

		public IFlowGraphBuilder<TOperation> Join()
		{
			if (openBranches.Count == 0)
				throw new InvalidOperationException(
					"No open parallel branches to join. Call AddParallel first.");

			// Create a join node (no operation payload).
			var joinNode = CreateOperationNode(default);

			// Wire all open branches into the join node.
			foreach (var branch in openBranches)
			{
				// If the branch has no sequential successor, wire it to the join.
				if (branch.SequentialNext.Count == 0)
				{
					branch.SequentialNext.Add(joinNode);
					joinNode.SequentialPrevious.Add(branch);
				}

				// Also add parallel edges for join detection.
				if (!joinNode.ParallelPrevious.Contains(branch))
				{
					joinNode.ParallelPrevious.Add(branch);
				}

				if (!branch.ParallelNext.Contains(joinNode))
				{
					branch.ParallelNext.Add(joinNode);
				}
			}

			// Wire the join node into the sequential chain after the fork point.
			var forkPoint = cursorPredecessor;

			if (cursorSuccessor != null)
			{
				joinNode.SequentialNext.Add(cursorSuccessor);
				cursorSuccessor.SequentialPrevious.Remove(forkPoint);
				cursorSuccessor.SequentialPrevious.Add(joinNode);
			}

			forkPoint.SequentialNext.Remove(cursorSuccessor);
			forkPoint.SequentialNext.Add(joinNode);

			// Advance cursor past the join.
			cursorPredecessor = joinNode;

			openBranches.Clear();

			return this;
		}

		#endregion

		#region Terminal

		public IFlowGraph<TOperation> Build()
		{
			var graph = FreezeGraph();

			// Validate the frozen graph.
			var validator = new FlowGraphValidator<TOperation>();
			var errors = validator.Validate(graph);

			foreach (var error in errors)
			{
				if (error.Severity == EFlowValidationSeverity.ERROR)
				{
					throw new InvalidOperationException(
						$"Pipeline graph validation failed: {error.Message}");
				}
			}

			return graph;
		}

		#endregion

		#region Internal helpers

		private MutableFlowNode<TOperation> CreateOperationNode(
			TOperation operation)
		{
			var node = new MutableFlowNode<TOperation>
			{
				Id = Guid.NewGuid(),
				Operation = operation,
				Stage = null,
				IsStageBoundary = false,
				IsStageStart = false
			};

			allNodes.Add(node);
			nodesById[node.Id] = node;

			return node;
		}

		private MutableFlowNode<TOperation> CreateStageBoundaryNode(
			string stageId,
			bool isStart)
		{
			var node = new MutableFlowNode<TOperation>
			{
				Id = Guid.NewGuid(),
				Operation = default,
				Stage = stageId,
				IsStageBoundary = true,
				IsStageStart = isStart
			};

			allNodes.Add(node);
			nodesById[node.Id] = node;

			return node;
		}

		private void InsertStageBetween(
			string stageId,
			MutableFlowNode<TOperation> predecessor,
			MutableFlowNode<TOperation> successor)
		{
			var startNode = CreateStageBoundaryNode(stageId, isStart: true);
			var finishNode = CreateStageBoundaryNode(stageId, isStart: false);

			// Wire: predecessor -> start -> finish -> successor.
			if (predecessor != null)
			{
				predecessor.SequentialNext.Remove(successor);
				predecessor.SequentialNext.Add(startNode);
				startNode.SequentialPrevious.Add(predecessor);
			}

			startNode.SequentialNext.Add(finishNode);
			finishNode.SequentialPrevious.Add(startNode);

			if (successor != null)
			{
				successor.SequentialPrevious.Remove(predecessor);
				successor.SequentialPrevious.Add(finishNode);
				finishNode.SequentialNext.Add(successor);
			}

			stageStarts[stageId] = startNode;
			stageFinishes[stageId] = finishNode;
			stageNames.Add(stageId);
		}

		private void InsertSequentialBetween(
			MutableFlowNode<TOperation> predecessor,
			MutableFlowNode<TOperation> node,
			MutableFlowNode<TOperation> successor)
		{
			if (predecessor != null)
			{
				predecessor.SequentialNext.Remove(successor);
				predecessor.SequentialNext.Add(node);
				node.SequentialPrevious.Add(predecessor);
			}

			if (successor != null)
			{
				successor.SequentialPrevious.Remove(predecessor);
				successor.SequentialPrevious.Add(node);
				node.SequentialNext.Add(successor);
			}
		}

		private MutableFlowNode<TOperation> FindLastNodeBefore(
			MutableFlowNode<TOperation> node)
		{
			return node.SequentialPrevious.Count > 0
				? node.SequentialPrevious[0]
				: pipelineStart;
		}

		private IFlowGraph<TOperation> FreezeGraph()
		{
			// Two-pass approach:
			// Pass 1: create all frozen node shells (no edges resolved).
			// Pass 2: resolve edges using the fully populated map.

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
					&& frozen.Stage != PIPELINE_START_STAGE
					&& frozen.Stage != PIPELINE_FINISH_STAGE)
				{
					if (frozen.IsStart)
						frozenStageStarts[frozen.Stage] = frozen;
					else
						frozenStageFinishes[frozen.Stage] = frozen;
				}
			}

			return new FlowGraph<TOperation>(
				nodeMap[pipelineStart],
				nodeMap[pipelineFinish],
				frozenAllNodes,
				new List<string>(stageNames),
				frozenStageStarts,
				frozenStageFinishes,
				frozenNodesById);
		}

		private void ValidateStageId(string stageId)
		{
			if (string.IsNullOrEmpty(stageId))
				throw new ArgumentException(
					"Stage ID cannot be null or empty.", nameof(stageId));
		}

		private void EnsureStageDoesNotExist(string stageId)
		{
			if (stageStarts.ContainsKey(stageId))
				throw new ArgumentException(
					$"Stage '{stageId}' is already registered.", nameof(stageId));
		}

		private void EnsureStageExists(string stageId)
		{
			if (!stageStarts.ContainsKey(stageId))
				throw new ArgumentException(
					$"Stage '{stageId}' does not exist.", nameof(stageId));
		}

		private void EnsureNodeExists(Guid nodeId)
		{
			if (!nodesById.ContainsKey(nodeId))
				throw new ArgumentException(
					$"Node with ID '{nodeId}' does not exist.", nameof(nodeId));
		}

		#endregion
	}
}
