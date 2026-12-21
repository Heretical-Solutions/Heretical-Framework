using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Validates a built <see cref="IFlowGraph{TOperation}"/> for structural
	/// correctness.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	/// <remarks>
	/// Validation checks include: DAG (no cycles), all nodes reachable from
	/// the pipeline start, a valid sequential path from start to finish, and
	/// no orphaned parallel branches. The compiler refuses to build an invalid
	/// graph and surfaces the returned errors.
	/// </remarks>
	public interface IFlowGraphValidator<TOperation>
	{
		/// <summary>
		/// Validates the specified graph.
		/// </summary>
		/// <param name="graph">The graph to validate.</param>
		/// <returns>
		/// A list of validation errors. An empty list means the graph is valid.
		/// </returns>
		IReadOnlyList<FlowValidationError> Validate(
			IFlowGraph<TOperation> graph);
	}
}
