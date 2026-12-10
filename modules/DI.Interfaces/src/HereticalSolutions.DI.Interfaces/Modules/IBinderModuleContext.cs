using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>Context presented to <see cref="IBinderModule.CanInstall"/>.</summary>
	public interface IBinderModuleContext
	{
		ICapabilityProvider Capabilities { get; }
		IReadOnlyDictionary<string, object> Properties { get; }
	}
}
