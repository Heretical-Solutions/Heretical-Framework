using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// A recipe DAG: nodes bound to recipes, edges expressed as upstream bindings
	/// (recipe dependencies form a DAG; cycles are rejected before the graph may
	/// execute).
	///
	/// <para>Dependency validation is performed by a built-in inline topological
	/// validator (iterative three-color reachability check, stack-safe for deep
	/// graphs); an externally backed validator can replace it.</para>
	/// </summary>
	public sealed class RecipeGraph
	{
		private readonly List<RecipeNode> nodes = new List<RecipeNode>();

		private readonly Dictionary<string, RecipeNode> nodesById
			= new Dictionary<string, RecipeNode>(StringComparer.Ordinal);

		// Adjacency: node id → ids of nodes that consume it (execution direction).
		private readonly Dictionary<string, List<string>> dependents
			= new Dictionary<string, List<string>>(StringComparer.Ordinal);

		/// <summary>All nodes, in registration order.</summary>
		public IReadOnlyList<RecipeNode> Nodes
		{
			get { return nodes; }
		}

		/// <summary>
		/// Adds a node. <paramref name="upstreams"/> lists the node ids whose
		/// products this node consumes (empty for the root import node).
		/// Registration is declarative: duplicate node ids and self-consumption
		/// are rejected here; unknown upstreams and dependency cycles are
		/// rejected by <see cref="GetExecutionOrder"/>, which the executor audits
		/// before ANY node runs — i.e. cycles are rejected before a graph may
		/// execute, never mid-run.
		/// </summary>
		public RecipeNode Add(IRecipe recipe, string nodeId, string[] upstreams = null, string parameters = null)
		{
			if (nodesById.ContainsKey(nodeId))
			{
				throw new RecipeGraphException(
					"Duplicate recipe node id '" + nodeId + "'.");
			}

			string[] upstreamCopy = upstreams != null
				? (string[])upstreams.Clone()
				: new string[0];

			for (int i = 0; i < upstreamCopy.Length; i++)
			{
				if (string.IsNullOrEmpty(upstreamCopy[i]))
				{
					throw new RecipeGraphException(
						"Recipe node '" + nodeId + "' binds a null or empty upstream id.");
				}

				if (string.Equals(upstreamCopy[i], nodeId, StringComparison.Ordinal))
				{
					throw new RecipeGraphException(
						"Recipe node '" + nodeId + "' consumes itself.");
				}
			}

			var node = new RecipeNode(nodeId, recipe, parameters);

			node.Upstreams = upstreamCopy;

			nodes.Add(node);

			nodesById.Add(nodeId, node);

			for (int i = 0; i < upstreamCopy.Length; i++)
			{
				List<string> consumers;

				if (!dependents.TryGetValue(upstreamCopy[i], out consumers))
				{
					consumers = new List<string>();

					dependents.Add(upstreamCopy[i], consumers);
				}

				consumers.Add(nodeId);
			}

			return node;
		}

		/// <summary>
		/// The full topological audit (used by tooling and the executor): unknown
		/// upstreams and dependency cycles are rejected with
		/// <see cref="RecipeGraphException"/>. Returns the deterministic
		/// execution order (Kahn's algorithm, ties broken by node id, ordinal).
		/// </summary>
		public string[] GetExecutionOrder()
		{
			// Unknown upstream bindings are rejected here (before any node runs).
			for (int i = 0; i < nodes.Count; i++)
			{
				for (int u = 0; u < nodes[i].Upstreams.Length; u++)
				{
					if (!nodesById.ContainsKey(nodes[i].Upstreams[u]))
					{
						throw new RecipeGraphException(
							"Recipe node '" + nodes[i].NodeId + "' binds unknown upstream node '"
							+ nodes[i].Upstreams[u] + "'.");
					}
				}
			}

			// In-degree in execution direction: how many upstreams each node has.
			var inDegree = new Dictionary<string, int>(nodes.Count, StringComparer.Ordinal);

			for (int i = 0; i < nodes.Count; i++)
				inDegree[nodes[i].NodeId] = nodes[i].Upstreams.Length;

			var ready = new List<string>();

			for (int i = 0; i < nodes.Count; i++)
			{
				if (nodes[i].Upstreams.Length == 0)
					ready.Add(nodes[i].NodeId);
			}

			ready.Sort(StringComparer.Ordinal);

			var order = new List<string>(nodes.Count);

			while (ready.Count > 0)
			{
				string current = ready[0];

				ready.RemoveAt(0);

				order.Add(current);

				List<string> consumers;

				if (!dependents.TryGetValue(current, out consumers))
					continue;

				// Deterministic propagation order.
				consumers.Sort(StringComparer.Ordinal);

				for (int i = 0; i < consumers.Count; i++)
				{
					string consumer = consumers[i];

					int remaining = inDegree[consumer] - 1;

					inDegree[consumer] = remaining;

					if (remaining == 0)
					{
						// Insert keeping `ready` sorted (no LINQ, no closures).
						int insertAt = ready.Count;

						for (int r = 0; r < ready.Count; r++)
						{
							if (string.CompareOrdinal(consumer, ready[r]) < 0)
							{
								insertAt = r;

								break;
							}
						}

						ready.Insert(insertAt, consumer);
					}
				}
			}

			if (order.Count != nodes.Count)
			{
				// Find a cycle participant for the error message.
				for (int i = 0; i < nodes.Count; i++)
				{
					if (inDegree[nodes[i].NodeId] > 0)
					{
						throw new RecipeGraphException(
							"Recipe graph contains a dependency cycle involving node '"
							+ nodes[i].NodeId + "'.");
					}
				}

				throw new RecipeGraphException("Recipe graph contains a dependency cycle.");
			}

			return order.ToArray();
		}

		/// <summary>Looks up a node by id; null when absent.</summary>
		public RecipeNode GetNode(string nodeId)
		{
			RecipeNode node;

			nodesById.TryGetValue(nodeId, out node);

			return node;
		}
	}
}
