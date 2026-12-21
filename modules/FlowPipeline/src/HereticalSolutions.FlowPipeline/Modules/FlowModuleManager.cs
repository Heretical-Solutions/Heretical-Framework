using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline.Modules
{
	/// <summary>
	/// Registry and execution coordinator for
	/// <see cref="IFlowModule{TOperation}"/> instances. Topologically sorts
	/// modules by their dependencies, filters by
	/// <see cref="IFlowModule{TOperation}.CanInstall"/>, and runs
	/// <see cref="IFlowModule{TOperation}.Install"/> in order.
	/// </summary>
	internal class FlowModuleManager<TOperation>
		: IFlowModuleManager<TOperation>
	{
		private readonly Dictionary<string, IFlowModule<TOperation>> modules =
			new Dictionary<string, IFlowModule<TOperation>>();

		private readonly IFlowModuleContext<TOperation> context;

		public FlowModuleManager(
			IFlowModuleContext<TOperation> context)
		{
			this.context = context;
		}

		public bool HasModule(string name)
		{
			return modules.ContainsKey(name);
		}

		public bool TryAddModule(IFlowModule<TOperation> module)
		{
			if (module == null)
				return false;

			if (string.IsNullOrEmpty(module.Name))
				return false;

			if (modules.ContainsKey(module.Name))
				return false;

			modules[module.Name] = module;
			return true;
		}

		public bool TryRemoveModule(string name)
		{
			return modules.Remove(name);
		}

		public IReadOnlyList<string> RunAll()
		{
			// Topological sort by dependencies.
			var sorted = TopologicalSort();

			var installed = new List<string>();

			foreach (var module in sorted)
			{
				if (module.CanInstall(context))
				{
					module.Install(context);
					installed.Add(module.Name);
				}
			}

			return installed;
		}

		/// <summary>
		/// Topologically sorts modules by their dependencies using Kahn's
		/// algorithm. Detects circular dependencies.
		/// </summary>
		private List<IFlowModule<TOperation>> TopologicalSort()
		{
			// Build in-degree map.
			var inDegree = new Dictionary<string, int>();
			var adjacency = new Dictionary<string, List<string>>();

			foreach (var kvp in modules)
			{
				var name = kvp.Key;
				var deps = kvp.Value.Dependencies;

				inDegree[name] = deps.Count;

				foreach (var dep in deps)
				{
					if (!adjacency.ContainsKey(dep))
						adjacency[dep] = new List<string>();

					adjacency[dep].Add(name);
				}
			}

			// Kahn's algorithm.
			var queue = new Queue<string>();
			var result = new List<IFlowModule<TOperation>>();

			foreach (var kvp in inDegree)
			{
				if (kvp.Value == 0)
					queue.Enqueue(kvp.Key);
			}

			while (queue.Count > 0)
			{
				var name = queue.Dequeue();
				result.Add(modules[name]);

				if (adjacency.TryGetValue(name, out var dependents))
				{
					foreach (var dependent in dependents)
					{
						inDegree[dependent]--;

						if (inDegree[dependent] == 0)
							queue.Enqueue(dependent);
					}
				}
			}

			// Check for circular dependencies.
			if (result.Count != modules.Count)
			{
				var remaining = new List<string>();

				foreach (var kvp in inDegree)
				{
					if (kvp.Value > 0)
						remaining.Add(kvp.Key);
				}

				throw new InvalidOperationException(
					$"Circular dependency detected among modules: " +
					$"{string.Join(", ", remaining)}");
			}

			return result;
		}
	}
}
