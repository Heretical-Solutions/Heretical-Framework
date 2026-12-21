using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.FlowPipeline.Compilers
{
	/// <summary>
	/// Compiles a validated <see cref="IFlowGraph{TOperation}"/> into an
	/// executable synchronous pipeline delegate. Thin wrapper over the async
	/// compiler.
	/// </summary>
	internal class SyncPipelineCompiler<TOperation>
		: ISyncPipelineCompiler<TOperation>
	{
		private readonly IAsyncPipelineCompiler<TOperation> asyncCompiler;

		public SyncPipelineCompiler(
			IAsyncPipelineCompiler<TOperation> asyncCompiler)
		{
			this.asyncCompiler = asyncCompiler;
		}

		public Action<CancellationToken> Compile(
			IFlowGraph<TOperation> graph)
		{
			var asyncPipeline = asyncCompiler.Compile(graph);

			return (cancellationToken) =>
			{
				asyncPipeline(cancellationToken, null)
					.GetAwaiter()
					.GetResult();
			};
		}
	}
}
