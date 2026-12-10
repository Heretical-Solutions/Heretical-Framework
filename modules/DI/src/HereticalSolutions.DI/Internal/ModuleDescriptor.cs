using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Internal
{
	/// <summary>Internal descriptor of a module before execution.</summary>
	internal sealed class ModuleDescriptor
	{
		public string Name;
		public IBinderModule Module;                 // null = implicit (attribute-grouped)
		public string[] Dependencies = Array.Empty<string>();
		public bool CanInstall = true;
		public bool IsImplicit => Module == null;
	}
}
