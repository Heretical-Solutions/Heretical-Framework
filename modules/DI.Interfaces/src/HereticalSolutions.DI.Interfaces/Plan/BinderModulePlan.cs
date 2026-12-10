using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>One ordered module in a plan.</summary>
	public sealed class BinderModulePlan
	{
		public BinderModulePlan(string moduleName, IReadOnlyList<BinderPlanEntry> binders)
		{
			ModuleName = moduleName;
			Binders = binders ?? new List<BinderPlanEntry>();
		}

		public string ModuleName { get; }
		public IReadOnlyList<BinderPlanEntry> Binders { get; }
	}
}
