using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Registry and execution coordinator for
	/// <see cref="IFlowModule{TOperation}"/> instances.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	/// <remarks>
	/// The manager registers modules, topologically sorts them by
	/// <see cref="IFlowModule{TOperation}.Dependencies"/>, filters by
	/// <see cref="IFlowModule{TOperation}.CanInstall"/>, and runs
	/// <see cref="IFlowModule{TOperation}.Install"/> in dependency order.
	/// Circular dependencies are detected and reported as errors.
	/// </remarks>
	public interface IFlowModuleManager<TOperation>
	{
		/// <summary>
		/// Checks whether a module with the specified name is registered.
		/// </summary>
		/// <param name="name">The module name.</param>
		/// <returns><c>true</c> if the module is registered.</returns>
		bool HasModule(string name);

		/// <summary>
		/// Registers a module.
		/// </summary>
		/// <param name="module">The module to register.</param>
		/// <returns>
		/// <c>true</c> if the module was added; <c>false</c> if a module with
		/// the same name is already registered.
		/// </returns>
		bool TryAddModule(IFlowModule<TOperation> module);

		/// <summary>
		/// Removes a module by name.
		/// </summary>
		/// <param name="name">The module name.</param>
		/// <returns>
		/// <c>true</c> if the module was removed; <c>false</c> if not found.
		/// </returns>
		bool TryRemoveModule(string name);

		/// <summary>
		/// Topologically sorts all registered modules by their dependencies,
		/// filters by <see cref="IFlowModule{TOperation}.CanInstall"/>, and
		/// runs <see cref="IFlowModule{TOperation}.Install"/> in order.
		/// </summary>
		/// <returns>
		/// The names of successfully installed modules, in installation order.
		/// </returns>
		IReadOnlyList<string> RunAll();
	}
}
