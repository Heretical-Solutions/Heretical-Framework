using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Resolution-side handle to a child scope. Disposes owned services where supported.
	/// </summary>
	public interface IScopedResolver : IDisposable
	{
		T Resolve<T>();
		object Resolve(Type type);
		bool TryResolve<T>(out T instance);
		bool IsRegistered<T>();
		bool IsRegistered(Type type);
	}
}
