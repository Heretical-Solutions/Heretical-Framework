using System;
using System.Threading;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Compiles a validated <see cref="IFlowGraph{TOperation}"/> into an
	/// executable synchronous pipeline delegate.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	/// <remarks>
	/// This is a thin wrapper over the async compiler. The sync delegate
	/// calls <c>.GetAwaiter().GetResult()</c> on the compiled async task.
	/// Cancellation is checked between nodes via
	/// <see cref="CancellationToken.ThrowIfCancellationRequested"/>.
	/// </remarks>
	public interface ISyncPipelineCompiler<TOperation>
	{
		/// <summary>
		/// Compiles the graph into an executable synchronous pipeline.
		/// </summary>
		/// <param name="graph">
		/// The validated graph to compile.
		/// </param>
		/// <returns>
		/// A delegate that executes the pipeline synchronously. The delegate
		/// accepts a <see cref="CancellationToken"/> for cooperative
		/// cancellation between nodes.
		/// </returns>
		/// <exception cref="InvalidOperationException">
		/// Thrown if the graph fails validation.
		/// </exception>
		Action<CancellationToken> Compile(
			IFlowGraph<TOperation> graph);
	}
}
