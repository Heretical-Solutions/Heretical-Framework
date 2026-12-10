using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Internal
{
	/// <summary>Internal descriptor of a single binder before execution.</summary>
	internal sealed class BinderDescriptor
	{
		public Type BinderType;
		public IBinder Instance;            // null when created via activator
		public int Priority;
		public Type[] BindTargets = Array.Empty<Type>();
		public Type[] Dependencies = Array.Empty<Type>();
		public Type Overrides;              // non-null when this binder overrides another
		public string Module;               // null = ungrouped
		public bool FromInstance => Instance != null;
	}
}
