using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>One ordered binder in a plan.</summary>
	public sealed class BinderPlanEntry
	{
		public BinderPlanEntry(Type binderType, int priority, IReadOnlyList<Type> bindTargets, IReadOnlyList<Type> dependencies)
		{
			BinderType = binderType;
			Priority = priority;
			BindTargets = bindTargets ?? Array.Empty<Type>();
			Dependencies = dependencies ?? Array.Empty<Type>();
		}

		public Type BinderType { get; }
		public int Priority { get; }
		public IReadOnlyList<Type> BindTargets { get; }
		public IReadOnlyList<Type> Dependencies { get; }
	}
}
