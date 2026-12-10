using System.Collections.Generic;

namespace HereticalSolutions.DAG
{
	/// <summary>
	/// Represents a mutable Directed Acyclic Graph (DAG).
	/// </summary>
	/// <typeparam name="TContents">The type of content stored in each node.</typeparam>
	public interface IDAG<TContents>
		: IReadOnlyDAG<TContents>
	{
		/// <summary>
		/// Creates and adds a new node to the graph.
		/// </summary>
		/// <param name="contents">The content to store in the new node.</param>
		/// <returns>The newly created node.</returns>
		IDAGNode<TContents> AddNode(
			TContents contents);

		/// <summary>
		/// Adds an existing node to the graph.
		/// </summary>
		/// <param name="node">The node to add to the graph.</param>
		void AddNode(
			IDAGNode<TContents> node);

		/// <summary>
		/// Removes a node from the graph, including all its connections.
		/// </summary>
		/// <param name="node">The node to remove.</param>
		void RemoveNode(
			IReadOnlyDAGNode<TContents> node);

		/// <summary>
		/// Creates a directed edge between two nodes.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		/// <returns>True if the edge was created, false if it would create a cycle.</returns>
		bool AddEdge(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to);

		/// <summary>
		/// Removes a directed edge between two nodes.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		void RemoveEdge(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to);

		/// <summary>
		/// Checks if adding an edge between two nodes would create a cycle.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		/// <returns>True if adding the edge would create a cycle, otherwise false.</returns>
		bool WouldCreateCycle(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to);
	}
}
