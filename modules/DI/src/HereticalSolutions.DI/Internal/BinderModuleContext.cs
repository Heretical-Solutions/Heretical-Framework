using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Internal
{
	/// <summary>Default <see cref="IBinderModuleContext"/>.</summary>
	internal sealed class BinderModuleContext : IBinderModuleContext
	{
		public BinderModuleContext(ICapabilityProvider capabilities, IReadOnlyDictionary<string, object> properties)
		{
			Capabilities = capabilities;
			Properties = properties ?? new Dictionary<string, object>();
		}

		public ICapabilityProvider Capabilities { get; }
		public IReadOnlyDictionary<string, object> Properties { get; }
	}
}
