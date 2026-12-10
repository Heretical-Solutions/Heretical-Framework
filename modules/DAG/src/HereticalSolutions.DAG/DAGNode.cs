using System;
using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.DAG
{
	/// <summary>
	/// Represents a node in a Directed Acyclic Graph (DAG).
	/// </summary>
	/// <typeparam name="TContents">The type of content stored in the node.</typeparam>
	public class DAGNode<TContents>
		: IDAGNode<TContents>
	{
		/// <summary>
		/// Gets or sets the content stored in this node.
		/// </summary>
		public TContents Contents { get; set; }

		/// <summary>
		/// The list of parent nodes (nodes with edges pointing to this node).
		/// </summary>
		private readonly List<IReadOnlyDAGNode<TContents>> parents;

		/// <summary>
		/// The list of child nodes (nodes this node has edges pointing to).
		/// </summary>
		private readonly List<IReadOnlyDAGNode<TContents>> children;

		/// <summary>
		/// Initializes a new instance of the <see cref="DAGNode{TContents}"/> class.
		/// </summary>
		/// <param name="contents">The content to store in the node.</param>
		public DAGNode(
			TContents contents)
		{
			Contents = contents;

			parents = new List<IReadOnlyDAGNode<TContents>>();

			children = new List<IReadOnlyDAGNode<TContents>>();
		}

		#region IReadOnlyDAGNode

		/// <summary>
		/// Gets a value indicating whether determines whether this node is a root node (has no parents).
		/// </summary>
		public bool IsRoot => parents.Count == 0;

		/// <summary>
		/// Gets a value indicating whether determines whether this node is a leaf node (has no children).
		/// </summary>
		public bool IsLeaf => children.Count == 0;

		/// <summary>
		/// Gets the number of child nodes.
		/// </summary>
		public int ChildCount => children.Count;

		/// <summary>
		/// Gets the number of parent nodes.
		/// </summary>
		public int ParentCount => parents.Count;

		/// <summary>
		/// Gets a read-only collection of child nodes.
		/// </summary>
		public IEnumerable<IReadOnlyDAGNode<TContents>> Children => children.AsReadOnly();

		/// <summary>
		/// Gets a read-only collection of parent nodes.
		/// </summary>
		public IEnumerable<IReadOnlyDAGNode<TContents>> Parents => parents.AsReadOnly();

		/// <summary>
		/// Checks if this node has a specific child.
		/// </summary>
		/// <param name="node">The node to check.</param>
		/// <returns>True if the node is a child, otherwise false.</returns>
		public bool HasChild(
			IReadOnlyDAGNode<TContents> node)
		{
			return children.Contains(node);
		}

		/// <summary>
		/// Checks if this node has a specific parent.
		/// </summary>
		/// <param name="node">The node to check.</param>
		/// <returns>True if the node is a parent, otherwise false.</returns>
		public bool HasParent(
			IReadOnlyDAGNode<TContents> node)
		{
			return parents.Contains(node);
		}

		#endregion

		#region IDAGNode

		/// <summary>
		/// Adds a child node to this node.
		/// </summary>
		/// <param name="child">The child node to add.</param>
		/// <param name="addToChildsParents">Whether to add this node to the child's parents.</param>
		public void AddChild(
			IReadOnlyDAGNode<TContents> child,
			bool addToChildsParents = true)
		{
			if (child == null)
			{
				throw new ArgumentNullException(nameof(child));
			}

			if (!children.Contains(child))
			{
				children.Add(child);

				if (addToChildsParents
					&& child is IDAGNode<TContents> dagChild)
				{
					dagChild.AddParent(
						this,
						false);
				}
			}
		}

		/// <summary>
		/// Removes a child node from this node.
		/// </summary>
		/// <param name="child">The child node to remove.</param>
		/// <param name="removeFromChildsParents">Whether to remove this node from the child's parents.</param>
		public void RemoveChild(
			IReadOnlyDAGNode<TContents> child,
			bool removeFromChildsParents = true)
		{
			if (child == null)
			{
				throw new ArgumentNullException(nameof(child));
			}

			if (children.Contains(child))
			{
				children.Remove(child);

				if (removeFromChildsParents
					&& child is IDAGNode<TContents> dagChild)
				{
					dagChild.RemoveParent(
						this,
						false);
				}
			}
		}

		/// <summary>
		/// Removes all child nodes from this node.
		/// </summary>
		/// <param name="removeFromChildrensParents">Whether to remove this node from all children's parents.</param>
		public void RemoveAllChildren(
			bool removeFromChildrensParents = true)
		{
			if (removeFromChildrensParents)
			{
				foreach (var child in children
					.OfType<IDAGNode<TContents>>()
					.ToList())
				{
					child.RemoveParent(
						this,
						false);
				}
			}

			children.Clear();
		}

		/// <summary>
		/// Adds a parent node to this node.
		/// </summary>
		/// <param name="parent">The parent node to add.</param>
		/// <param name="addToParentsChildren">Whether to add this node to the parent's children.</param>
		public void AddParent(
			IReadOnlyDAGNode<TContents> parent,
			bool addToParentsChildren = true)
		{
			if (parent == null)
			{
				throw new ArgumentNullException(nameof(parent));
			}

			if (!parents.Contains(parent))
			{
				parents.Add(parent);

				if (addToParentsChildren
					&& parent is IDAGNode<TContents> dagParent)
				{
					dagParent.AddChild(
						this,
						false);
				}
			}
		}

		/// <summary>
		/// Removes a parent node from this node.
		/// </summary>
		/// <param name="parent">The parent node to remove.</param>
		/// <param name="removeFromParentsChildren">Whether to remove this node from the parent's children.</param>
		public void RemoveParent(
			IReadOnlyDAGNode<TContents> parent,
			bool removeFromParentsChildren = true)
		{
			if (parent == null)
			{
				throw new ArgumentNullException(nameof(parent));
			}

			if (parents.Contains(parent))
			{
				parents.Remove(parent);

				if (removeFromParentsChildren
					&& parent is IDAGNode<TContents> dagParent)
				{
					dagParent.RemoveChild(
						this,
						false);
				}
			}
		}

		/// <summary>
		/// Removes all parent nodes from this node.
		/// </summary>
		/// <param name="removeFromParentsChildren">Whether to remove this node from all parents' children.</param>
		public void RemoveAllParents(
			bool removeFromParentsChildren = true)
		{
			if (removeFromParentsChildren)
			{
				foreach (var parent in parents
					.OfType<IDAGNode<TContents>>()
					.ToList())
				{
					parent.RemoveChild(
						this,
						false);
				}
			}

			parents.Clear();
		}

		#endregion
	}
}
