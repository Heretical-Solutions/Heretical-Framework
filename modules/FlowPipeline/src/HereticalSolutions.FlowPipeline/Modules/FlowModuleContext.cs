using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline.Modules
{
	/// <summary>
	/// Default implementation of <see cref="IFlowModuleContext{TOperation}"/>.
	/// Provides access to named pipeline builders.
	/// </summary>
	internal class FlowModuleContext<TOperation>
		: IFlowModuleContext<TOperation>
	{
		private readonly Dictionary<string, IFlowGraphBuilder<TOperation>> builders;

		public FlowModuleContext()
		{
			builders = new Dictionary<string, IFlowGraphBuilder<TOperation>>();
		}

		public FlowModuleContext(
			Dictionary<string, IFlowGraphBuilder<TOperation>> builders)
		{
			this.builders = builders;
		}

		public IFlowGraphBuilder<TOperation> GetBuilder(string pipelineName)
		{
			return builders[pipelineName];
		}

		public IReadOnlyDictionary<string, IFlowGraphBuilder<TOperation>> Builders =>
			builders;

		/// <summary>
		/// Registers a builder with the specified name.
		/// </summary>
		public void RegisterBuilder(
			string name,
			IFlowGraphBuilder<TOperation> builder)
		{
			builders[name] = builder;
		}
	}
}
