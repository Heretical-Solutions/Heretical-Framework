using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Tests.Fakes
{
	/// <summary>Tracks which types were registered (for validation tests).</summary>
	public class FakeResolvableContainer : IResolvableContainer
	{
		public readonly HashSet<Type> Registered = new HashSet<Type>();

		public void Mark(Type t) => Registered.Add(t);

		public EFeatureSupport SupportLevel(EContainerFeature feature) => EFeatureSupport.Native;

		public T Resolve<T>() => (T)Resolve(typeof(T));
		public object Resolve(Type type) => throw new InvalidOperationException("fake");
		public bool TryResolve<T>(out T instance) { instance = default; return Registered.Contains(typeof(T)); }
		public bool IsRegistered<T>() => Registered.Contains(typeof(T));
		public bool IsRegistered(Type type) => Registered.Contains(type);
		public IReadOnlyList<T> ResolveAll<T>() => new List<T>();
		public T ResolveKeyed<T>(object key) => default;
		public Lazy<T> ResolveLazy<T>() => new Lazy<T>(() => default(T));
		public T ResolveOptional<T>() where T : class => null;
		public IEnumerable<T> ResolveEnumerable<T>() => new List<T>();
		public IScopedResolver CreateScope() => throw new InvalidOperationException("fake");
	}
}
