using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A named, dependency-ordered bundle of binders.
	/// </summary>
	public interface IBinderModule
	{
		string Name { get; }

		/// <summary>Names of modules that must install before this one.</summary>
		IReadOnlyList<string> Dependencies { get; }

		/// <summary>Pre-flight check; false = skip this module.</summary>
		bool CanInstall(IBinderModuleContext context);

		IEnumerable<System.Type> GetBinderTypes();

		IEnumerable<IBinder> GetBinderInstances();
	}
}
