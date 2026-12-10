using System;
using System.Collections.Generic;
using System.Reflection;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Discovers concrete <see cref="IBinder"/> types with <see cref="BinderAttribute"/>
	/// in an explicit set of assemblies. Never scans the whole AppDomain.
	/// </summary>
	public sealed class ReflectionBinderSource : IBinderSource
	{
		private readonly List<Assembly> assemblies;
		private readonly string module;

		/// <param name="assemblies">The assemblies to scan.</param>
		/// <param name="module">Optional module tag applied to every discovered binder.</param>
		public ReflectionBinderSource(IEnumerable<Assembly> assemblies, string module = null)
		{
			this.assemblies = assemblies != null ? new List<Assembly>(assemblies) : new List<Assembly>();
			this.module = module;
		}

		public ReflectionBinderSource(params Assembly[] assemblies)
			: this((IEnumerable<Assembly>)assemblies, null) { }

		/// <summary>Module tag applied to discovered binders (null = ungrouped).</summary>
		public string Module => module;

		public IEnumerable<Type> GetBinderTypes()
		{
			foreach (var assembly in assemblies)
			{
				Type[] types;
				try
				{
					types = assembly.GetTypes();
				}
				catch (ReflectionTypeLoadException ex)
				{
					types = Array.FindAll(ex.Types, t => t != null);
				}

				foreach (var type in types)
				{
					if (type.IsAbstract || type.IsInterface)
						continue;

					if (!typeof(IBinder).IsAssignableFrom(type))
						continue;

					if (type.GetCustomAttribute<BinderAttribute>() == null)
						continue;

					yield return type;
				}
			}
		}

		public IEnumerable<IBinder> GetBinderInstances()
		{
			yield break;
		}

		public IEnumerable<IBinderModule> GetModules()
		{
			yield break;
		}
	}
}
