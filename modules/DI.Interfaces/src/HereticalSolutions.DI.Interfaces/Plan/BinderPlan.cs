using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.DI
{
	/// <summary>Immutable result of planning: ordered modules and binders.</summary>
	public sealed class BinderPlan
	{
		public BinderPlan(IReadOnlyList<BinderModulePlan> modules, IReadOnlyList<BinderPlanEntry> executionOrder)
		{
			Modules = modules ?? new List<BinderModulePlan>();
			ExecutionOrder = executionOrder ?? new List<BinderPlanEntry>();
		}

		public IReadOnlyList<BinderModulePlan> Modules { get; }

		/// <summary>Global execution order across all modules (dependency-honored).</summary>
		public IReadOnlyList<BinderPlanEntry> ExecutionOrder { get; }

		/// <summary>All binders, in execution order.</summary>
		public IReadOnlyList<BinderPlanEntry> OrderedBinders => ExecutionOrder;

		/// <summary>Human-readable dump of the ordered plan.</summary>
		public string ToHumanReadable()
		{
			var sb = new StringBuilder();
			sb.AppendLine("=== Binder Plan ===");
			foreach (var module in Modules)
			{
				sb.AppendLine($"[Module] {module.ModuleName}");
				int i = 1;
				foreach (var binder in module.Binders)
				{
					string targets = binder.BindTargets.Count > 0
						? string.Join(", ", System.Linq.Enumerable.Select(binder.BindTargets, t => t.Name))
						: "no explicit targets";
					sb.AppendLine($"  {i}. {binder.BinderType.Name} (p={binder.Priority}) binds: {targets}");
					i++;
				}
			}
			sb.AppendLine("--- Execution order (global, dependency-honored) ---");
			for (int i = 0; i < ExecutionOrder.Count; i++)
				sb.AppendLine($"{i + 1}. {ExecutionOrder[i].BinderType.Name}");
			sb.AppendLine("===================");
			return sb.ToString();
		}
	}
}
