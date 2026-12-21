using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// A pluggable module that contributes nodes to pipeline builders.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	/// <remarks>
	/// <para>
	/// Modules are the primary composition mechanism for the Flow pipeline.
	/// Each module declares where it attaches in the pipeline (at a stage
	/// boundary, before/after a stage, in parallel or sequentially) and can
	/// be added or removed without affecting other modules. There is no
	/// single monolithic file describing the entire sequence.
	/// </para>
	/// <para>
	/// Example: a Physics module might install itself at the
	/// <c>"Physics"</c> stage, adding initialization at stage start and
	/// cleanup at stage end. A Rendering module might declare a dependency
	/// on Physics and install itself after the <c>"Physics"</c> stage.
	/// </para>
	/// </remarks>
	public interface IFlowModule<TOperation>
	{
		/// <summary>
		/// Unique module identifier. Used for dependency resolution.
		/// </summary>
		string Name { get; }

		/// <summary>
		/// Names of modules that must install before this one.
		/// </summary>
		/// <remarks>
		/// The module manager topologically sorts by these dependencies.
		/// An empty list means no dependencies. Circular dependencies are
		/// detected and reported as errors.
		/// </remarks>
		IReadOnlyList<string> Dependencies { get; }

		/// <summary>
		/// Pre-flight check. Return <c>false</c> to skip installation
		/// (e.g., a required stage doesn't exist in the target builder).
		/// </summary>
		/// <param name="context">
		/// The module installation context, providing access to named
		/// pipeline builders.
		/// </param>
		/// <returns>
		/// <c>true</c> if the module can be installed; <c>false</c> to skip.
		/// </returns>
		bool CanInstall(IFlowModuleContext<TOperation> context);

		/// <summary>
		/// Performs the installation — calls builder methods to add nodes
		/// at stages or positions.
		/// </summary>
		/// <param name="context">
		/// The module installation context, providing access to named
		/// pipeline builders.
		/// </param>
		void Install(IFlowModuleContext<TOperation> context);
	}
}
