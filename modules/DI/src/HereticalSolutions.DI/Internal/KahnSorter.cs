using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.DI.Internal
{
	/// <summary>
	/// Deterministic topological sort (Kahn's algorithm) with a stable tie-break.
	/// Dependencies always precede dependents; among simultaneously-ready nodes the
	/// supplied priority (then ordinal name) decides. Cycles throw with the full path.
	/// </summary>
	/// <typeparam name="T">Node payload type.</typeparam>
	internal static class KahnSorter<T>
	{
		/// <summary>
		/// Sorts <paramref name="nodes"/> so that every dependency appears before its dependents.
		/// </summary>
		/// <param name="nodes">All nodes.</param>
		/// <param name="dependenciesOf">Returns the set of nodes a given node depends on (must be a subset of <paramref name="nodes"/>).</param>
		/// <param name="priorityOf">Higher runs earlier among simultaneously-ready nodes.</param>
		/// <param name="nameOf">Stable ordinal name used to break priority ties deterministically.</param>
		/// <param name="nodeLabel">Used to render the cycle path on failure.</param>
		public static List<T> Sort(
			IReadOnlyCollection<T> nodes,
			Func<T, IEnumerable<T>> dependenciesOf,
			Func<T, int> priorityOf,
			Func<T, string> nameOf,
			Func<T, string> nodeLabel)
		{
			// Build in-degree map and reverse adjacency (dependency -> dependents).
			var inDegree = new Dictionary<T, int>();
			var dependents = new Dictionary<T, List<T>>();

			foreach (var node in nodes)
			{
				if (!inDegree.ContainsKey(node))
					inDegree[node] = 0;

				foreach (var dep in dependenciesOf(node) ?? Array.Empty<T>())
				{
					inDegree[node] = inDegree[node] + 1;

					if (!dependents.TryGetValue(dep, out var list))
					{
						list = new List<T>();
						dependents[dep] = list;
					}

					list.Add(node);

					if (!inDegree.ContainsKey(dep))
						inDegree[dep] = 0;
				}
			}

			// Ready set: nodes with in-degree 0, ordered by (-priority, name ordinal).
			var ready = new List<T>();

			foreach (var kvp in inDegree)
			{
				if (kvp.Value == 0)
					ready.Add(kvp.Key);
			}

			SortReady(ready, priorityOf, nameOf);

			var result = new List<T>(nodes.Count);

			while (ready.Count > 0)
			{
				// Dequeue the front (highest priority, then name).
				var node = ready[0];
				ready.RemoveAt(0);

				result.Add(node);

				if (dependents.TryGetValue(node, out var deps))
				{
					foreach (var dependent in deps)
					{
						inDegree[dependent]--;

						if (inDegree[dependent] == 0)
						{
							ready.Add(dependent);
						}
					}

					SortReady(ready, priorityOf, nameOf);
				}
			}

			if (result.Count != nodes.Count)
			{
				string cyclePath = ExtractCyclePath(nodes, dependenciesOf, nodeLabel);

				throw new BinderCycleException(
					$"Circular dependency detected. Cycle: {cyclePath}");
			}

			return result;
		}

		private static void SortReady(List<T> ready, Func<T, int> priorityOf, Func<T, string> nameOf)
		{
			ready.Sort((a, b) =>
			{
				int byPriority = priorityOf(b).CompareTo(priorityOf(a)); // higher first

				if (byPriority != 0)
					return byPriority;

				return string.CompareOrdinal(nameOf(a), nameOf(b));
			});
		}

		private static string ExtractCyclePath(
			IReadOnlyCollection<T> nodes,
			Func<T, IEnumerable<T>> dependenciesOf,
			Func<T, string> nodeLabel)
		{
			// DFS from any unvisited node, tracking the recursion stack, until a repeat.
			var state = new Dictionary<T, int>(); // 0=unvisited,1=in stack,2=done
			var stack = new List<T>();

			foreach (var node in nodes)
				state[node] = 0;

			foreach (var node in nodes)
			{
				if (state[node] == 0 && DfsCycle(node, dependenciesOf, state, stack))
				{
					// stack currently holds the cycle path ending at the repeated node.
					var sb = new StringBuilder();
					for (int i = 0; i < stack.Count; i++)
					{
						if (i > 0) sb.Append(" -> ");
						sb.Append(nodeLabel(stack[i]));
					}
					return sb.ToString();
				}
			}

			return "(cycle path unavailable)";
		}

		private static bool DfsCycle(
			T node,
			Func<T, IEnumerable<T>> dependenciesOf,
			Dictionary<T, int> state,
			List<T> stack)
		{
			state[node] = 1;
			stack.Add(node);

			foreach (var dep in dependenciesOf(node) ?? Array.Empty<T>())
			{
				if (!state.ContainsKey(dep))
					continue;

				if (state[dep] == 1)
				{
					// Found a back edge — trim stack to the cycle start.
					int start = stack.IndexOf(dep);
					if (start > 0)
						stack.RemoveRange(0, start);
					stack.Add(dep); // close the loop
					return true;
				}

				if (state[dep] == 0 && DfsCycle(dep, dependenciesOf, state, stack))
					return true;
			}

			stack.RemoveAt(stack.Count - 1);
			state[node] = 2;
			return false;
		}
	}
}
