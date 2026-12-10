using System.Collections.Generic;

namespace HereticalSolutions.DAG
{
	/// <summary>
	/// Represents a read-only node in a Directed Acyclic Graph (DAG).
	/// </summary>
	/// <typeparam name="TContents">The type of content stored in the node.</typeparam>
	public interface IReadOnlyDAGNode<TContents>
	{
		/// <summary>
		/// Gets the content stored in this node.
		/// </summary>
		TContents Contents { get; }

		/// <summary>
		/// Gets a value indicating whether determines whether this node is a root node (has no parents).
		/// </summary>
		bool IsRoot { get; }

		/// <summary>
		/// Gets a value indicating whether determines whether this node is a leaf node (has no children).
		/// </summary>
		bool IsLeaf { get; }

		/// <summary>
		/// Gets the number of child nodes.
		/// </summary>
		int ChildCount { get; }

		/// <summary>
		/// Gets the number of parent nodes.
		/// </summary>
		int ParentCount { get; }

		/// <summary>
		/// Gets a read-only collection of child nodes.
		/// </summary>
		IEnumerable<IReadOnlyDAGNode<TContents>> Children { get; }

		/// <summary>
		/// Gets a read-only collection of parent nodes.
		/// </summary>
		IEnumerable<IReadOnlyDAGNode<TContents>> Parents { get; }

		/// <summary>
		/// Checks if this node has a specific child.
		/// </summary>
		/// <param name="node">The node to check.</param>
		/// <returns>True if the node is a child, otherwise false.</returns>
		bool HasChild(
			IReadOnlyDAGNode<TContents> node);

		/// <summary>
		/// Checks if this node has a specific parent.
		/// </summary>
		/// <param name="node">The node to check.</param>
		/// <returns>True if the node is a parent, otherwise false.</returns>
		bool HasParent(
			IReadOnlyDAGNode<TContents> node);
	}
}
