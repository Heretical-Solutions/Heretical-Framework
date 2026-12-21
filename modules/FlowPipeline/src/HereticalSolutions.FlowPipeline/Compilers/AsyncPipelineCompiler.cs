using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.FlowPipeline.Compilers
{
	/// <summary>
	/// Compiles a validated <see cref="IFlowGraph{TOperation}"/> into an
	/// executable async pipeline delegate using structured concurrency.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The compiler pre-computes execution waves at compile time. Nodes in
	/// the same wave have all dependencies satisfied by previous waves.
	/// </para>
	/// <para>
	/// The pipeline delegate executes synchronously when all operations are
	/// synchronous (return <see cref="Task.CompletedTask"/>). It only yields
	/// to the thread pool when an operation returns a non-completed task.
	/// This avoids deadlocking single-threaded synchronization contexts
	/// (e.g., Unity EditMode test runner).
	/// </para>
	/// </remarks>
	internal class AsyncPipelineCompiler<TOperation>
		: IAsyncPipelineCompiler<TOperation>
	{
		public Func<CancellationToken, IProgress<float>, Task> Compile(
			IFlowGraph<TOperation> graph)
		{
			// Validate first.
			var validator = new FlowGraphValidator<TOperation>();
			var errors = validator.Validate(graph);

			foreach (var error in errors)
			{
				if (error.Severity == EFlowValidationSeverity.ERROR)
				{
					throw new InvalidOperationException(
						$"Cannot compile invalid pipeline graph: {error.Message}");
				}
			}

			int totalNodes = graph.NodeCount;

			// Pre-compute the dependency map at compile time.
			var dependencies = BuildDependencyMap(graph);

			// Pre-compute the topological execution waves at compile time.
			var executionWaves = BuildExecutionWaves(graph, dependencies);

			return (cancellationToken, progress) =>
			{
				// Execute the pipeline synchronously when possible.
				// Only return a non-completed Task if an operation is truly async.
				return ExecuteWavesSync(
					executionWaves, totalNodes, cancellationToken, progress);
			};
		}

		/// <summary>
		/// Executes all waves sequentially. Within each wave, nodes execute
		/// concurrently if there are multiple, or inline if there's only one.
		/// This method is synchronous — it only returns a non-completed Task
		/// if an operation is truly async (returns a non-completed Task).
		/// </summary>
		private static Task ExecuteWavesSync(
			List<List<IFlowNode<TOperation>>> waves,
			int totalNodes,
			CancellationToken cancellationToken,
			IProgress<float> progress)
		{
			int completedNodes = 0;

			foreach (var wave in waves)
			{
				cancellationToken.ThrowIfCancellationRequested();

				if (wave.Count == 1)
				{
					// Single node — execute inline.
					var task = ExecuteNodeSync(wave[0], cancellationToken);

					if (!task.IsCompleted)
					{
						// Operation is truly async — continue asynchronously.
						return ContinueAsync(
							task, waves, wave, completedNodes, totalNodes,
							cancellationToken, progress);
					}

					// Check for exceptions on completed tasks.
					if (task.IsFaulted)
					{
						return task; // Propagate the faulted task.
					}

					completedNodes++;
					progress?.Report((float)completedNodes / totalNodes);
				}
				else
				{
					// Multiple independent nodes — execute concurrently.
					var waveTasks = new Task[wave.Count];
					bool anyAsync = false;

					for (int i = 0; i < wave.Count; i++)
					{
						waveTasks[i] = ExecuteNodeSync(wave[i], cancellationToken);

						if (!waveTasks[i].IsCompleted)
							anyAsync = true;
					}

					if (anyAsync)
					{
						// At least one operation is async — continue asynchronously.
						return ContinueWaveAsync(
							waveTasks, waves, wave, completedNodes, totalNodes,
							cancellationToken, progress);
					}

					// Check for exceptions on completed tasks.
					foreach (var t in waveTasks)
					{
						if (t.IsFaulted)
							return t; // Propagate the faulted task.
					}

					completedNodes += wave.Count;
					progress?.Report((float)completedNodes / totalNodes);
				}
			}

			return Task.CompletedTask;
		}

		/// <summary>
		/// Continues execution asynchronously after an async operation in a
		/// single-node wave.
		/// </summary>
		private static async Task ContinueAsync(
			Task pendingTask,
			List<List<IFlowNode<TOperation>>> waves,
			List<IFlowNode<TOperation>> currentWave,
			int completedNodes,
			int totalNodes,
			CancellationToken cancellationToken,
			IProgress<float> progress)
		{
			await pendingTask.ConfigureAwait(false);

			completedNodes++;
			progress?.Report((float)completedNodes / totalNodes);

			// Continue with remaining waves.
			bool foundCurrent = false;

			foreach (var wave in waves)
			{
				if (!foundCurrent)
				{
					if (wave == currentWave)
						foundCurrent = true;

					continue;
				}

				cancellationToken.ThrowIfCancellationRequested();

				if (wave.Count == 1)
				{
					await ExecuteNodeAsync(wave[0], cancellationToken)
						.ConfigureAwait(false);

					completedNodes++;
					progress?.Report((float)completedNodes / totalNodes);
				}
				else
				{
					var waveTasks = new Task[wave.Count];

					for (int i = 0; i < wave.Count; i++)
						waveTasks[i] = ExecuteNodeAsync(wave[i], cancellationToken);

					await Task.WhenAll(waveTasks).ConfigureAwait(false);

					completedNodes += wave.Count;
					progress?.Report((float)completedNodes / totalNodes);
				}
			}
		}

		/// <summary>
		/// Continues execution asynchronously after an async operation in a
		/// multi-node wave.
		/// </summary>
		private static async Task ContinueWaveAsync(
			Task[] pendingWaveTasks,
			List<List<IFlowNode<TOperation>>> waves,
			List<IFlowNode<TOperation>> currentWave,
			int completedNodes,
			int totalNodes,
			CancellationToken cancellationToken,
			IProgress<float> progress)
		{
			await Task.WhenAll(pendingWaveTasks).ConfigureAwait(false);

			completedNodes += currentWave.Count;
			progress?.Report((float)completedNodes / totalNodes);

			// Continue with remaining waves.
			bool foundCurrent = false;

			foreach (var wave in waves)
			{
				if (!foundCurrent)
				{
					if (wave == currentWave)
						foundCurrent = true;

					continue;
				}

				cancellationToken.ThrowIfCancellationRequested();

				if (wave.Count == 1)
				{
					await ExecuteNodeAsync(wave[0], cancellationToken)
						.ConfigureAwait(false);

					completedNodes++;
					progress?.Report((float)completedNodes / totalNodes);
				}
				else
				{
					var waveTasks = new Task[wave.Count];

					for (int i = 0; i < wave.Count; i++)
						waveTasks[i] = ExecuteNodeAsync(wave[i], cancellationToken);

					await Task.WhenAll(waveTasks).ConfigureAwait(false);

					completedNodes += wave.Count;
					progress?.Report((float)completedNodes / totalNodes);
				}
			}
		}

		/// <summary>
		/// Executes a single node's operation synchronously if possible.
		/// Returns a completed task for sync operations, or the operation's
		/// task for async operations.
		/// </summary>
		private static Task ExecuteNodeSync(
			IFlowNode<TOperation> node,
			CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (node.Operation is Func<CancellationToken, Task> asyncOp)
			{
				return asyncOp(cancellationToken);
			}
			else if (node.Operation is Action syncOp)
			{
				syncOp();
			}

			return Task.CompletedTask;
		}

		/// <summary>
		/// Executes a single node's operation asynchronously.
		/// </summary>
		private static async Task ExecuteNodeAsync(
			IFlowNode<TOperation> node,
			CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (node.Operation is Func<CancellationToken, Task> asyncOp)
			{
				await asyncOp(cancellationToken).ConfigureAwait(false);
			}
			else if (node.Operation is Action syncOp)
			{
				syncOp();
			}
		}

		/// <summary>
		/// Builds a list of execution waves using Kahn's algorithm for
		/// topological sorting. Nodes in the same wave have all their
		/// dependencies satisfied by previous waves.
		/// </summary>
		private List<List<IFlowNode<TOperation>>> BuildExecutionWaves(
			IFlowGraph<TOperation> graph,
			Dictionary<Guid, List<Guid>> dependencies)
		{
			var waves = new List<List<IFlowNode<TOperation>>>();
			var assigned = new HashSet<Guid>();
			var remaining = new List<IFlowNode<TOperation>>(graph.AllNodes);

			while (remaining.Count > 0)
			{
				var wave = new List<IFlowNode<TOperation>>();

				for (int i = remaining.Count - 1; i >= 0; i--)
				{
					var node = remaining[i];
					bool allDepsSatisfied = true;

					foreach (var depId in dependencies[node.Id])
					{
						if (!assigned.Contains(depId))
						{
							allDepsSatisfied = false;
							break;
						}
					}

					if (allDepsSatisfied)
					{
						wave.Add(node);
						remaining.RemoveAt(i);
					}
				}

				if (wave.Count == 0)
				{
					// Circular dependency — should have been caught by
					// validation. Break to avoid infinite loop.
					break;
				}

				foreach (var node in wave)
					assigned.Add(node.Id);

				waves.Add(wave);
			}

			return waves;
		}

		/// <summary>
		/// Builds a map of node ID → list of node IDs that must complete
		/// before this node can execute.
		/// </summary>
		private Dictionary<Guid, List<Guid>> BuildDependencyMap(
			IFlowGraph<TOperation> graph)
		{
			var map = new Dictionary<Guid, List<Guid>>(graph.NodeCount);

			foreach (var node in graph.AllNodes)
			{
				var deps = new List<Guid>();

				foreach (var pred in node.SequentialPrevious)
					deps.Add(pred.Id);

				foreach (var pred in node.ParallelPrevious)
				{
					if (!deps.Contains(pred.Id))
						deps.Add(pred.Id);
				}

				map[node.Id] = deps;
			}

			return map;
		}
	}
}
