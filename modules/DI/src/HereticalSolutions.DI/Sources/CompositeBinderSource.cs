using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Union of several sources. Duplicate binder types are deduplicated;
	/// instances take precedence over types of the same binder class.
	/// </summary>
	public sealed class CompositeBinderSource : IBinderSource
	{
		private readonly List<IBinderSource> sources;

		public CompositeBinderSource(params IBinderSource[] sources)
		{
			this.sources = sources != null ? new List<IBinderSource>(sources) : new List<IBinderSource>();
		}

		public IEnumerable<Type> GetBinderTypes()
		{
			var seenInstances = new HashSet<Type>();
			foreach (var source in sources)
			foreach (var instance in source.GetBinderInstances() ?? Array.Empty<IBinder>())
				seenInstances.Add(instance.GetType());

			var seenTypes = new HashSet<Type>();
			foreach (var source in sources)
			{
				foreach (var type in source.GetBinderTypes() ?? Array.Empty<Type>())
				{
					if (seenInstances.Contains(type))
						continue; // instance wins

					if (seenTypes.Add(type))
						yield return type;
				}
			}
		}

		public IEnumerable<IBinder> GetBinderInstances()
		{
			var seen = new HashSet<Type>();
			foreach (var source in sources)
			{
				foreach (var instance in source.GetBinderInstances() ?? Array.Empty<IBinder>())
				{
					if (instance == null)
						continue;

					if (seen.Add(instance.GetType()))
						yield return instance;
				}
			}
		}

		public IEnumerable<IBinderModule> GetModules()
		{
			var seen = new HashSet<string>();
			foreach (var source in sources)
			{
				foreach (var module in source.GetModules() ?? Array.Empty<IBinderModule>())
				{
					if (module == null || module.Name == null)
						continue;

					if (seen.Add(module.Name))
						yield return module;
				}
			}
		}
	}
}
