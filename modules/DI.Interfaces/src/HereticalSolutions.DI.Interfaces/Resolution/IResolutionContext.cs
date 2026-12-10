using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A resolution view passed to factory delegates so they can depend on other
	/// services being built by the container.
	/// </summary>
	public interface IResolutionContext
	{
		object Resolve(Type type);
		T Resolve<T>();
		object ResolveKeyed(Type type, object key);
		bool TryResolve(Type type, out object instance);
	}
}
