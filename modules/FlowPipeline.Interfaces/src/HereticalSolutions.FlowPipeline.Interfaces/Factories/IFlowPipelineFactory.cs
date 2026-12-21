namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Creates all Flow pipeline components: builders, validators, compilers,
	/// and module managers.
	/// </summary>
	/// <remarks>
	/// This is the entry point for the Flow pipeline system. All components
	/// are created through this factory to ensure consistent configuration
	/// (e.g., shared logger, shared validator instance).
	/// </remarks>
	public interface IFlowPipelineFactory
	{
		/// <summary>
		/// Creates a new graph builder for constructing pipeline DAGs.
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <returns>A new mutable graph builder.</returns>
		IFlowGraphBuilder<TOperation> CreateBuilder<TOperation>();

		/// <summary>
		/// Creates a new graph validator.
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <returns>A new graph validator.</returns>
		IFlowGraphValidator<TOperation> CreateValidator<TOperation>();

		/// <summary>
		/// Creates a new async pipeline compiler.
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <returns>A new async pipeline compiler.</returns>
		IAsyncPipelineCompiler<TOperation> CreateAsyncCompiler<TOperation>();

		/// <summary>
		/// Creates a new sync pipeline compiler (thin wrapper over async).
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <returns>A new sync pipeline compiler.</returns>
		ISyncPipelineCompiler<TOperation> CreateSyncCompiler<TOperation>();

		/// <summary>
		/// Creates a new module manager for coordinating module installation.
		/// </summary>
		/// <typeparam name="TOperation">
		/// The type of the operation payload carried by nodes.
		/// </typeparam>
		/// <returns>A new module manager.</returns>
		IFlowModuleManager<TOperation> CreateModuleManager<TOperation>();
	}
}
