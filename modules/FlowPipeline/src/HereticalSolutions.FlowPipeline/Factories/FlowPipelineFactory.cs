using HereticalSolutions.FlowPipeline.Builders;
using HereticalSolutions.FlowPipeline.Compilers;
using HereticalSolutions.FlowPipeline.Modules;

namespace HereticalSolutions.FlowPipeline.Factories
{
	/// <summary>
	/// Default implementation of <see cref="IFlowPipelineFactory"/>.
	/// Creates all Flow pipeline components.
	/// </summary>
	public class FlowPipelineFactory
		: IFlowPipelineFactory
	{
		public IFlowGraphBuilder<TOperation> CreateBuilder<TOperation>()
		{
			return new FlowGraphBuilder<TOperation>();
		}

		public IFlowGraphValidator<TOperation> CreateValidator<TOperation>()
		{
			return new FlowGraphValidator<TOperation>();
		}

		public IAsyncPipelineCompiler<TOperation> CreateAsyncCompiler<TOperation>()
		{
			return new AsyncPipelineCompiler<TOperation>();
		}

		public ISyncPipelineCompiler<TOperation> CreateSyncCompiler<TOperation>()
		{
			return new SyncPipelineCompiler<TOperation>(
				new AsyncPipelineCompiler<TOperation>());
		}

		public IFlowModuleManager<TOperation> CreateModuleManager<TOperation>()
		{
			return new FlowModuleManager<TOperation>(
				new FlowModuleContext<TOperation>());
		}

		/// <summary>
		/// Creates a module manager with a pre-populated context.
		/// </summary>
		public IFlowModuleManager<TOperation> CreateModuleManager<TOperation>(
			IFlowModuleContext<TOperation> context)
		{
			return new FlowModuleManager<TOperation>(context);
		}

		/// <summary>
		/// Creates a new module context for registering builders.
		/// </summary>
		public IFlowModuleContext<TOperation> CreateModuleContext<TOperation>()
		{
			return new FlowModuleContext<TOperation>();
		}
	}
}
