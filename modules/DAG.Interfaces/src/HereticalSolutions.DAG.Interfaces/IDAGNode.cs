using System.Collections.Generic;

namespace HereticalSolutions.DAG
{
	/// <summary>
	/// Represents a mutable node in a Directed Acyclic Graph (DAG).
	/// </summary>
	/// <typeparam name="TContents">The type of content stored in the node.</typeparam>
	public interface IDAGNode<TContents>
		: IReadOnlyDAGNode<TContents>
	{
		/// <summary>
		/// Gets or sets the content stored in this node.
		/// </summary>
		new TContents Contents { get; set; }

		/// <summary>
		/// Adds a child node to this node.
		/// </summary>
		/// <param name="child">The child node to add.</param>
		/// <param name="addToChildsParents">Whether to add this node to the child's parents.</param>
		void AddChild(
			IReadOnlyDAGNode<TContents> child,
			bool addToChildsParents = true);

		/// <summary>
		/// Removes a child node from this node.
		/// </summary>
		/// <param name="child">The child node to remove.</param>
		/// <param name="removeFromChildsParents">Whether to remove this node from the child's parents.</param>
		void RemoveChild(
			IReadOnlyDAGNode<TContents> child,
			bool removeFromChildsParents = true);

		/// <summary>
		/// Removes all child nodes from this node.
		/// </summary>
		/// <param name="removeFromChildrensParents">Whether to remove this node from all children's parents.</param>
		void RemoveAllChildren(
			bool removeFromChildrensParents = true);

		/// <summary>
		/// Adds a parent node to this node.
		/// </summary>
		/// <param name="parent">The parent node to add.</param>
		/// <param name="addToParentsChildren">Whether to add this node to the parent's children.</param>
		void AddParent(
			IReadOnlyDAGNode<TContents> parent,
			bool addToParentsChildren = true);

		/// <summary>
		/// Removes a parent node from this node.
		/// </summary>
		/// <param name="parent">The parent node to remove.</param>
		/// <param name="removeFromParentsChildren">Whether to remove this node from the parent's children.</param>
		void RemoveParent(
			IReadOnlyDAGNode<TContents> parent,
			bool removeFromParentsChildren = true);

		/// <summary>
		/// Removes all parent nodes from this node.
		/// </summary>
		/// <param name="removeFromParentsChildren">Whether to remove this node from all parents' children.</param>
		void RemoveAllParents(
			bool removeFromParentsChildren = true);
	}
}
