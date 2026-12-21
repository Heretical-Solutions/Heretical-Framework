using System;
using System.Collections.Generic;
using System.Threading;

using HereticalSolutions.FlowPipeline;

namespace HereticalSolutions.Entities.Systems
{
	/// <summary>
	/// Sync-native executor for FlowPipeline graphs of Action operations.
	///
	/// Why this exists: FlowPipeline's SyncPipelineCompiler wraps the async
	/// compiler with GetAwaiter().GetResult() — a documented hardlock hazard in
	/// Unity's headless EditMode runner. The frame loop is always all-Action
	/// sequential, so we keep FlowPipeline's builder/validator for structure
	/// and walk execution waves directly with zero Task machinery (topological
	/// waves via Kahn's algorithm, mirroring
	/// AsyncPipelineCompiler.BuildExecutionWaves).
	///
	/// Frame-loop constraints enforced here: Action operations only, no
	/// parallel branches.
	/// </summary>
	public static class SyncWaveExecutor
	{
		public static Action<CancellationToken> Compile(IFlowGraph<Action> graph)
		{
			var waves = BuildWaves(graph);

			return cancellationToken =>
			{
				foreach (var wave in waves)
				{
					foreach (var node in wave)
					{
						cancellationToken.ThrowIfCancellationRequested();

						// Stage boundary nodes carry a null (default) operation.
						node.Operation?.Invoke();
					}
				}
			};
		}

		private static List<List<IFlowNode<Action>>> BuildWaves(IFlowGraph<Action> graph)
		{
			var dependencyCount = new Dictionary<Guid, int>();
			var dependents = new Dictionary<Guid, List<IFlowNode<Action>>>();
			var byId = new Dictionary<Guid, IFlowNode<Action>>();

			foreach (var node in graph.AllNodes)
			{
				if (node.ParallelNext.Count > 0 || node.ParallelPrevious.Count > 0)
				{
					throw new InvalidOperationException(
						"Frame-loop graphs must be sequential (no parallel branches)");
				}

				byId[node.Id] = node;
				dependencyCount[node.Id] = node.SequentialPrevious.Count;

				foreach (var previous in node.SequentialPrevious)
				{
					if (!dependents.TryGetValue(previous.Id, out var list))
						dependents[previous.Id] = list = new List<IFlowNode<Action>>();

					list.Add(node);
				}
			}

			var waves = new List<List<IFlowNode<Action>>>();
			var frontier = new List<IFlowNode<Action>>();

			foreach (var node in graph.AllNodes)
			{
				if (dependencyCount[node.Id] == 0)
					frontier.Add(node);
			}

			int processed = 0;

			while (frontier.Count > 0)
			{
				waves.Add(frontier);
				processed += frontier.Count;

				var next = new List<IFlowNode<Action>>();

				foreach (var node in frontier)
				{
					if (!dependents.TryGetValue(node.Id, out var list))
						continue;

					foreach (var dependent in list)
					{
						if (--dependencyCount[dependent.Id] == 0)
							next.Add(dependent);
					}
				}

				frontier = next;
			}

			if (processed != graph.AllNodes.Count)
				throw new InvalidOperationException("Cycle detected in a frozen flow graph");

			return waves;
		}
	}
}
