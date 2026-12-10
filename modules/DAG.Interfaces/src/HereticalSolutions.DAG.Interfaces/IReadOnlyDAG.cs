using System.Collections.Generic;

namespace HereticalSolutions.DAG
{
	/// <summary>
	/// Represents a read-only Directed Acyclic Graph (DAG).
	/// </summary>
	/// <typeparam name="TContents">The type of content stored in each node.</typeparam>
	public interface IReadOnlyDAG<TContents>
	{
		/// <summary>
		/// Gets a read-only collection of all nodes in the graph.
		/// </summary>
		IEnumerable<IReadOnlyDAGNode<TContents>> Nodes { get; }

		/// <summary>
		/// Gets the number of nodes in the graph.
		/// </summary>
		int NodeCount { get; }

		/// <summary>
		/// Gets all root nodes (nodes with no parents) in the graph.
		/// </summary>
		/// <returns>A collection of all root nodes.</returns>
		IEnumerable<IReadOnlyDAGNode<TContents>> GetRootNodes();

		/// <summary>
		/// Gets all leaf nodes (nodes with no children) in the graph.
		/// </summary>
		/// <returns>A collection of all leaf nodes.</returns>
		IEnumerable<IReadOnlyDAGNode<TContents>> GetLeafNodes();

		/// <summary>
		/// Checks if there is a path from one node to another.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		/// <returns>True if there is a path, otherwise false.</returns>
		bool IsReachable(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to);

		/// <summary>
		/// Performs a topological sort of the nodes in the graph.
		/// </summary>
		/// <returns>An ordered collection of nodes such that for every directed edge (u, v), u comes before v in the collection.</returns>
		IEnumerable<IReadOnlyDAGNode<TContents>> TopologicalSort();
	}
}
