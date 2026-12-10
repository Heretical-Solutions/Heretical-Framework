using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Manually-registered binder types and instances. AOT-safe.
	/// </summary>
	public sealed class ListBinderSource : IBinderSource
	{
		private readonly List<Type> binderTypes = new List<Type>();
		private readonly List<IBinder> binderInstances = new List<IBinder>();
		private readonly List<IBinderModule> modules = new List<IBinderModule>();
		private readonly Dictionary<Type, string> binderModules = new Dictionary<Type, string>();

		public ListBinderSource AddBinder<T>(string module = null) where T : IBinder
		{
			binderTypes.Add(typeof(T));
			if (module != null) binderModules[typeof(T)] = module;
			return this;
		}

		public ListBinderSource AddBinder(Type binderType, string module = null)
		{
			if (binderType == null) throw new ArgumentNullException(nameof(binderType));
			binderTypes.Add(binderType);
			if (module != null) binderModules[binderType] = module;
			return this;
		}

		public ListBinderSource AddBinderInstance(IBinder instance)
		{
			if (instance == null) throw new ArgumentNullException(nameof(instance));
			binderInstances.Add(instance);
			return this;
		}

		public ListBinderSource AddBinderFactory(Func<IBinder> factory)
		{
			if (factory == null) throw new ArgumentNullException(nameof(factory));
			binderInstances.Add(factory());
			return this;
		}

		public ListBinderSource AddModule(IBinderModule module)
		{
			if (module == null) throw new ArgumentNullException(nameof(module));
			modules.Add(module);
			return this;
		}

		/// <summary>Module tag explicitly assigned to a binder type (null = use attribute/none).</summary>
		public bool TryGetModule(Type binderType, out string module) => binderModules.TryGetValue(binderType, out module);

		public IEnumerable<Type> GetBinderTypes() => binderTypes;

		public IEnumerable<IBinder> GetBinderInstances() => binderInstances;

		public IEnumerable<IBinderModule> GetModules() => modules;
	}
}
