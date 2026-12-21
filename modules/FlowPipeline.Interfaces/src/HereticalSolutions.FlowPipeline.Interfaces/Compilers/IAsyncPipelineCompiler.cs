using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Compiles a validated <see cref="IFlowGraph{TOperation}"/> into an
	/// executable async pipeline delegate.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	public interface IAsyncPipelineCompiler<TOperation>
	{
		/// <summary>
		/// Compiles the graph into an executable async pipeline.
		/// </summary>
		/// <param name="graph">
		/// The validated graph to compile. Must pass
		/// <see cref="IFlowGraphValidator{TOperation}.Validate"/> with no
		/// <see cref="EFlowValidationSeverity.ERROR"/> entries.
		/// </param>
		/// <returns>
		/// A delegate that executes the pipeline. The delegate:
		/// <list type="bullet">
		///   <item>Accepts a <see cref="CancellationToken"/> for cooperative
		///   cancellation between nodes.</item>
		///   <item>Accepts an optional <see cref="IProgress{Single}"/> that
		///   reports <c>completedNodes / totalNodes</c> after each node.
		///   May be <c>null</c>.</item>
		///   <item>Completes when <b>all</b> branches complete (not just the
		///   main chain).</item>
		///   <item>Propagates exceptions from any branch to the caller.</item>
		///   <item>Is re-runnable — each invocation is independent; no shared
		///   mutable state between runs.</item>
		/// </list>
		/// </returns>
		/// <exception cref="InvalidOperationException">
		/// Thrown if the graph fails validation.
		/// </exception>
		Func<CancellationToken, IProgress<float>, Task> Compile(
			IFlowGraph<TOperation> graph);
	}
}
