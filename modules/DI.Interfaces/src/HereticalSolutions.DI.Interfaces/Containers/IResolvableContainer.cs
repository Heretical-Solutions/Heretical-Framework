using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Resolution-phase container. Registration is no longer legal.
	/// </summary>
	public interface IResolvableContainer : ICapabilityProvider
	{
		T Resolve<T>();
		object Resolve(Type type);
		bool TryResolve<T>(out T instance);
		bool IsRegistered<T>();
		bool IsRegistered(Type type);

		IReadOnlyList<T> ResolveAll<T>();
		T ResolveKeyed<T>(object key);
		Lazy<T> ResolveLazy<T>();
		T ResolveOptional<T>() where T : class;
		IEnumerable<T> ResolveEnumerable<T>();

		/// <summary>Resolution-side view of a child scope.</summary>
		IScopedResolver CreateScope();
	}
}
