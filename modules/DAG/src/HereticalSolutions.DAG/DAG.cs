using System;
using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.DAG
{
	/// <summary>
	/// Represents a Directed Acyclic Graph (DAG).
	/// </summary>
	/// <typeparam name="TContents">The type of content stored in each node.</typeparam>
	public class DAG<TContents>
		: IDAG<TContents>
	{
		/// <summary>
		/// The list of all nodes in the graph.
		/// </summary>
		private readonly List<IReadOnlyDAGNode<TContents>> nodes;

		/// <summary>
		/// Initializes a new instance of the <see cref="DAG{TContents}"/> class.
		/// </summary>
		public DAG(
			List<IReadOnlyDAGNode<TContents>> nodes)
		{
			this.nodes =
				nodes
				?? throw new ArgumentNullException(nameof(nodes));
		}

		#region IReadOnlyDAG

		/// <summary>
		/// Gets a read-only collection of all nodes in the graph.
		/// </summary>
		public IEnumerable<IReadOnlyDAGNode<TContents>> Nodes => nodes.AsReadOnly();

		/// <summary>
		/// Gets the number of nodes in the graph.
		/// </summary>
		public int NodeCount => nodes.Count;

		/// <summary>
		/// Gets all root nodes (nodes with no parents) in the graph.
		/// </summary>
		/// <returns>A collection of all root nodes.</returns>
		public IEnumerable<IReadOnlyDAGNode<TContents>> GetRootNodes()
		{
			return nodes.Where(node =>
				node.ParentCount == 0);
		}

		/// <summary>
		/// Gets all leaf nodes (nodes with no children) in the graph.
		/// </summary>
		/// <returns>A collection of all leaf nodes.</returns>
		public IEnumerable<IReadOnlyDAGNode<TContents>> GetLeafNodes()
		{
			return nodes.Where(node =>
				node.ChildCount == 0);
		}

		/// <summary>
		/// Checks if there is a path from one node to another.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		/// <returns>True if there is a path, otherwise false.</returns>
		public bool IsReachable(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to)
		{
			if (from == null)
			{
				throw new ArgumentNullException(nameof(from));
			}

			if (to == null)
			{
				throw new ArgumentNullException(nameof(to));
			}

			if (from == to)
			{
				return true;
			}

			var visited = new HashSet<IReadOnlyDAGNode<TContents>>();

			var queue = new Queue<IReadOnlyDAGNode<TContents>>();

			queue.Enqueue(from);

			visited.Add(from);

			while (queue.Count > 0)
			{
				var current = queue.Dequeue();

				foreach (var child in current.Children)
				{
					if (child == to)
					{
						return true;
					}

					if (!visited.Contains(child))
					{
						visited.Add(child);

						queue.Enqueue(child);
					}
				}
			}

			return false;
		}

		/// <summary>
		/// Performs a topological sort of the nodes in the graph.
		/// </summary>
		/// <returns>An ordered collection of nodes such that for every directed edge (u, v), u comes before v in the collection.</returns>
		public IEnumerable<IReadOnlyDAGNode<TContents>> TopologicalSort()
		{
			var result = new List<IReadOnlyDAGNode<TContents>>();

			var visited = new HashSet<IReadOnlyDAGNode<TContents>>();

			var temp = new HashSet<IReadOnlyDAGNode<TContents>>(); // For cycle detection

			foreach (var node in nodes)
			{
				if (!visited.Contains(node))
				{
					TopologicalSortUtil(
						node,
						visited,
						temp,
						result);
				}
			}

			// The result list is in reverse order, so reverse it
			result.Reverse();

			return result;
		}

		/// <summary>
		/// Utility function for topological sort.
		/// </summary>
		private void TopologicalSortUtil(
			IReadOnlyDAGNode<TContents> node,
			HashSet<IReadOnlyDAGNode<TContents>> visited,
			HashSet<IReadOnlyDAGNode<TContents>> temp,
			List<IReadOnlyDAGNode<TContents>> result)
		{
			if (temp.Contains(node))
			{
				throw new InvalidOperationException("Graph contains a cycle which is invalid for a DAG");
			}

			if (!visited.Contains(node))
			{
				temp.Add(node);

				foreach (var child in node.Children)
				{
					TopologicalSortUtil(
						child,
						visited,
						temp,
						result);
				}

				temp.Remove(node);

				visited.Add(node);

				result.Add(node);
			}
		}

		#endregion

		#region IDAG

		/// <summary>
		/// Creates and adds a new node to the graph.
		/// </summary>
		/// <param name="contents">The content to store in the new node.</param>
		/// <returns>The newly created node.</returns>
		public IDAGNode<TContents> AddNode(
			TContents contents)
		{
			var node = new DAGNode<TContents>(
				contents);

			nodes.Add(node);

			return node;
		}

		/// <summary>
		/// Adds an existing node to the graph.
		/// </summary>
		/// <param name="node">The node to add to the graph.</param>
		public void AddNode(
			IDAGNode<TContents> node)
		{
			if (node == null)
			{
				throw new ArgumentNullException(nameof(node));
			}

			if (!nodes.Contains(node))
			{
				nodes.Add(node);
			}
		}

		/// <summary>
		/// Removes a node from the graph, including all its connections.
		/// </summary>
		/// <param name="node">The node to remove.</param>
		public void RemoveNode(
			IReadOnlyDAGNode<TContents> node)
		{
			if (node == null)
			{
				throw new ArgumentNullException(nameof(node));
			}

			if (nodes.Contains(
				node))
			{
				// If this is a DAGNode, use its methods to clean connections
				if (node is IDAGNode<TContents> dagNode)
				{
					dagNode.RemoveAllChildren();

					dagNode.RemoveAllParents();
				}

				// Remove the node from the graph
				nodes.Remove(
					node);
			}
		}

		/// <summary>
		/// Creates a directed edge between two nodes.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		/// <returns>True if the edge was created, false if it would create a cycle.</returns>
		public bool AddEdge(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to)
		{
			if (from == null)
			{
				throw new ArgumentNullException(nameof(from));
			}

			if (to == null)
			{
				throw new ArgumentNullException(nameof(to));
			}

			// Check if adding this edge would create a cycle
			if (WouldCreateCycle(
				from,
				to))
			{
				return false; // Cannot add edge as it would create a cycle
			}

			// Make sure both nodes are in the graph
			if (!nodes.Contains(from))
			{
				nodes.Add(from);
			}

			if (!nodes.Contains(to))
			{
				nodes.Add(to);
			}

			// Add the edge
			if (from is IDAGNode<TContents> dagFrom)
			{
				dagFrom.AddChild(to);

				return true;
			}

			return false; // Cannot add edge if 'from' is not a mutable node
		}

		/// <summary>
		/// Removes a directed edge between two nodes.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		public void RemoveEdge(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to)
		{
			if (from == null)
			{
				throw new ArgumentNullException(nameof(from));
			}

			if (to == null)
			{
				throw new ArgumentNullException(nameof(to));
			}

			if (from is IDAGNode<TContents> dagFrom)
			{
				dagFrom.RemoveChild(to);
			}
		}

		/// <summary>
		/// Checks if adding an edge between two nodes would create a cycle.
		/// </summary>
		/// <param name="from">The source node.</param>
		/// <param name="to">The target node.</param>
		/// <returns>True if adding the edge would create a cycle, otherwise false.</returns>
		public bool WouldCreateCycle(
			IReadOnlyDAGNode<TContents> from,
			IReadOnlyDAGNode<TContents> to)
		{
			// If they're the same node, adding an edge would create a self-loop
			if (from == to)
			{
				return true;
			}

			// If 'to' is already a parent of 'from', adding an edge from 'from' to 'to' would create a cycle
			if (from.HasParent(to))
			{
				return true;
			}

			// Check if there's a path from 'to' to 'from', which would create a cycle
			return IsReachable(
				to,
				from);
		}

		#endregion
	}
}
