using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Marks a class as a binder and declares its ordering + targets + owning module.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
	public sealed class BinderAttribute : Attribute
	{
		public BinderAttribute(
			int priority = 0,
			Type[] bindTargets = null,
			Type[] dependencies = null,
			string module = null)
		{
			Priority = priority;
			BindTargets = bindTargets ?? Array.Empty<Type>();
			Dependencies = dependencies ?? Array.Empty<Type>();
			Module = module;
		}

		/// <summary>Higher runs earlier among binders that are simultaneously ready.</summary>
		public int Priority { get; }

		/// <summary>Service types this binder promises to register.</summary>
		public Type[] BindTargets { get; }

		/// <summary>Other binder types that must execute before this one.</summary>
		public Type[] Dependencies { get; }

		/// <summary>Owning module name (null = ungrouped).</summary>
		public string Module { get; }
	}
}
