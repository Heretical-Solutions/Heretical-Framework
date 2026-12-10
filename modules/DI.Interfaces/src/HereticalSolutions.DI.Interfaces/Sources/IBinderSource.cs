using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>Produces the set of binder types/instances/modules to orchestrate.</summary>
	public interface IBinderSource
	{
		IEnumerable<Type> GetBinderTypes();
		IEnumerable<IBinder> GetBinderInstances();   // default empty
		IEnumerable<IBinderModule> GetModules();     // default empty
	}
}
