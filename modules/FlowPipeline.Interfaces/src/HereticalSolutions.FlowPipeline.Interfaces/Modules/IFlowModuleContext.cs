using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// The context provided to <see cref="IFlowModule{TOperation}"/> during
	/// installation. Provides access to named pipeline builders.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	public interface IFlowModuleContext<TOperation>
	{
		/// <summary>
		/// Gets the pipeline builder with the specified name.
		/// </summary>
		/// <param name="pipelineName">
		/// The name of the pipeline builder to retrieve.
		/// </param>
		/// <returns>The pipeline builder.</returns>
		/// <exception cref="System.Collections.Generic.KeyNotFoundException">
		/// Thrown if no builder with the specified name exists.
		/// </exception>
		IFlowGraphBuilder<TOperation> GetBuilder(string pipelineName);

		/// <summary>
		/// All registered pipeline builders, keyed by name.
		/// </summary>
		IReadOnlyDictionary<string, IFlowGraphBuilder<TOperation>> Builders { get; }
	}
}
