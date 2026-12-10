using System;
using System.Collections.Generic;
using System.Reflection;
using HereticalSolutions.DI.Internal;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Discovers binders/modules from explicit sources, orders them, executes them
	/// against a registration container, builds it, and optionally validates targets.
	/// </summary>
	public sealed class BinderRegistry
	{
		private const string UngroupedModuleName = "(ungrouped)";

		private readonly IBinderSource source;
		private readonly IBinderActivator activator;
		private readonly BinderRegistrySettings settings;

		public BinderRegistry(
			IBinderSource source,
			IBinderActivator activator = null,
			BinderRegistrySettings settings = null)
		{
			this.source = source ?? throw new ArgumentNullException(nameof(source));
			this.activator = activator ?? new DefaultBinderActivator();
			this.settings = settings ?? new BinderRegistrySettings();
		}

		/// <summary>Collect → resolve deps → sort modules → sort binders. Throws on hard errors.</summary>
		public BinderPlan Plan()
		{
			var binders = CollectBinders();

			ResolveBinderDependencies(binders);

			var modules = CollectModules();

			return SortAndGroup(binders, modules);
		}

		/// <summary>Plan, execute all binders against the container, then Build().</summary>
		public IResolvableContainer Initialize(IRegistrationContainer container)
		{
			if (container == null) throw new ArgumentNullException(nameof(container));

			var plan = Plan();

			Execute(plan, container);

			var resolvable = container.Build();

			if (settings.ValidateBindTargets)
				ValidateAgainst(resolvable, plan);

			return resolvable;
		}

		/// <summary>Post-build: every declared bind target must be registered.</summary>
		public void ValidateAgainst(IResolvableContainer container, BinderPlan plan)
		{
			if (container == null) throw new ArgumentNullException(nameof(container));
			if (plan == null) throw new ArgumentNullException(nameof(plan));

			var missing = new List<string>();

			foreach (var module in plan.Modules)
			foreach (var entry in module.Binders)
			{
				foreach (var target in entry.BindTargets)
				{
					if (target == null) continue;

					bool registered;
					try { registered = container.IsRegistered(target); }
					catch (ContainerPhaseException) { registered = false; }

					if (!registered)
						missing.Add($"{entry.BinderType.Name} -> {target.Name}");
				}
			}

			if (missing.Count > 0)
			{
				throw new BinderValidationException(
					"Declared bind targets were not registered: " + string.Join(", ", missing));
			}
		}

		// ---- Pipeline internals ----

		private List<BinderDescriptor> CollectBinders()
		{
			var byType = new Dictionary<Type, BinderDescriptor>();
			var listSource = source as ListBinderSource;

			foreach (var type in source.GetBinderTypes() ?? Array.Empty<Type>())
			{
				if (type == null) continue;
				if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters) continue;
				if (!typeof(IBinder).IsAssignableFrom(type)) continue;

				var attribute = type.GetCustomAttribute<BinderAttribute>();
				if (attribute == null) continue;

				if (byType.ContainsKey(type)) continue;

				byType[type] = new BinderDescriptor
				{
					BinderType = type,
					Priority = attribute.Priority,
					BindTargets = attribute.BindTargets ?? Array.Empty<Type>(),
					Dependencies = attribute.Dependencies ?? Array.Empty<Type>(),
					Overrides = type.GetCustomAttribute<BinderOverrideAttribute>()?.OverriddenBinder,
					Module = ResolveModuleTag(type, attribute, listSource)
				};
			}

			foreach (var instance in source.GetBinderInstances() ?? Array.Empty<IBinder>())
			{
				if (instance == null) continue;

				var type = instance.GetType();
				var attribute = type.GetCustomAttribute<BinderAttribute>();

				// Instance beats type.
				byType[type] = new BinderDescriptor
				{
					BinderType = type,
					Instance = instance,
					Priority = attribute?.Priority ?? 0,
					BindTargets = attribute?.BindTargets ?? Array.Empty<Type>(),
					Dependencies = attribute?.Dependencies ?? Array.Empty<Type>(),
					Overrides = type.GetCustomAttribute<BinderOverrideAttribute>()?.OverriddenBinder,
					Module = ResolveModuleTag(type, attribute, listSource)
				};
			}

			return new List<BinderDescriptor>(byType.Values);
		}

		private static string ResolveModuleTag(Type type, BinderAttribute attribute, ListBinderSource listSource)
		{
			// Explicit source tag wins; then the attribute; then ungrouped.
			if (listSource != null && listSource.TryGetModule(type, out var tag) && tag != null)
				return tag;

			return attribute?.Module;
		}

		private List<ModuleDescriptor> CollectModules()
		{
			var result = new List<ModuleDescriptor>();
			var context = new BinderModuleContext(null, null); // capabilities not available pre-build

			foreach (var module in source.GetModules() ?? Array.Empty<IBinderModule>())
			{
				if (module == null || string.IsNullOrEmpty(module.Name)) continue;

				bool canInstall = true;
				try { canInstall = module.CanInstall(context); }
				catch { canInstall = false; }

				result.Add(new ModuleDescriptor
				{
					Name = module.Name,
					Module = module,
					Dependencies = module.Dependencies != null
						? new List<string>(module.Dependencies).ToArray()
						: Array.Empty<string>(),
					CanInstall = canInstall
				});
			}

			return result;
		}

		private void ResolveBinderDependencies(List<BinderDescriptor> binders)
		{
			var known = new HashSet<Type>();
			foreach (var b in binders) known.Add(b.BinderType);

			foreach (var binder in binders)
			{
				foreach (var dependency in binder.Dependencies)
				{
					if (dependency == null) continue;

					if (dependency == binder.BinderType)
						throw new BinderCycleException($"Binder {binder.BinderType.Name} depends on itself.");

					if (!typeof(IBinder).IsAssignableFrom(dependency) ||
						dependency.GetCustomAttribute<BinderAttribute>() == null)
					{
						throw new BinderDependencyException(
							$"Binder {binder.BinderType.Name} declares dependency {dependency.Name}, " +
							$"which is not a valid [Binder] IBinder.");
					}

					if (!known.Contains(dependency))
					{
						throw new BinderDependencyException(
							$"Binder {binder.BinderType.Name} declares dependency {dependency.Name}, " +
							$"which was not discovered. Was its assembly/source added?");
					}
				}

				// Validate override target.
				if (binder.Overrides != null)
				{
					if (binder.Overrides == binder.BinderType)
						throw new BinderCycleException($"Binder {binder.BinderType.Name} overrides itself.");

					if (!known.Contains(binder.Overrides))
					{
						throw new BinderDependencyException(
							$"Binder {binder.BinderType.Name} overrides {binder.Overrides.Name}, " +
							$"which was not discovered.");
					}
				}
			}
		}

		private BinderPlan SortAndGroup(
			List<BinderDescriptor> binders,
			List<ModuleDescriptor> explicitModules)
		{
			// Group binders by module name.
			var moduleToBinders = new Dictionary<string, List<BinderDescriptor>>();
			foreach (var b in binders)
			{
				string moduleName = b.Module ?? UngroupedModuleName;
				if (!moduleToBinders.TryGetValue(moduleName, out var list))
				{
					list = new List<BinderDescriptor>();
					moduleToBinders[moduleName] = list;
				}
				list.Add(b);
			}

			// Build the full module set: explicit modules + implicit (attribute-grouped) ones.
			var allModuleNames = new HashSet<string>(moduleToBinders.Keys);
			var explicitByName = new Dictionary<string, ModuleDescriptor>();

			foreach (var m in explicitModules)
			{
				explicitByName[m.Name] = m;
				allModuleNames.Add(m.Name);

				// Ensure every explicit module has a binder bucket even if empty.
				if (!moduleToBinders.ContainsKey(m.Name))
					moduleToBinders[m.Name] = new List<BinderDescriptor>();
			}

			// Module-level dependencies (from explicit modules only).
			var moduleDeps = new Dictionary<string, string[]>();
			foreach (var name in allModuleNames)
			{
				moduleDeps[name] = explicitByName.TryGetValue(name, out var md)
					? md.Dependencies
					: Array.Empty<string>();
			}

			// Validate module dependencies reference known modules.
			foreach (var name in allModuleNames)
			{
				foreach (var dep in moduleDeps[name])
				{
					if (dep == null) continue;
					if (!allModuleNames.Contains(dep))
					{
						throw new BinderDependencyException(
							$"Module '{name}' declares dependency on unknown module '{dep}'.");
					}
				}
			}

			// Sort modules by name-keyed Kahn.
			var moduleNameList = new List<string>(allModuleNames);
			var orderedModuleNames = KahnSorter<string>.Sort(
				moduleNameList,
				m => moduleDeps.TryGetValue(m, out var deps) ? deps : Array.Empty<string>(),
				m => 0,
				m => m,
				m => m);

			// Global binder sort across ALL binders (cross-module dependencies honored),
			// restricted to binders whose module is installed (CanInstall true).
			var binderByType = new Dictionary<Type, BinderDescriptor>();
			foreach (var b in binders)
				binderByType[b.BinderType] = b;

			var installedBinders = new List<BinderDescriptor>();
			foreach (var b in binders)
			{
				string moduleName = b.Module ?? UngroupedModuleName;
				bool canInstall = !explicitByName.TryGetValue(moduleName, out var md) || md.CanInstall;
				if (canInstall)
					installedBinders.Add(b);
			}

			var globallyOrdered = KahnSorter<BinderDescriptor>.Sort(
				installedBinders,
				b => ResolveCrossModuleDeps(b, binderByType, installedBinders),
				b => b.Priority,
				b => b.BinderType.FullName,
				b => b.BinderType.Name);

			// Execution rank per binder type, from the global sort.
			var rank = new Dictionary<Type, int>();
			for (int i = 0; i < globallyOrdered.Count; i++)
				rank[globallyOrdered[i].BinderType] = i;

			// Build per-module plans (order by global rank), and the global execution order.
			var result = new List<BinderModulePlan>();
			var executionOrder = new List<BinderPlanEntry>();

			foreach (var moduleName in orderedModuleNames)
			{
				bool canInstall = !explicitByName.TryGetValue(moduleName, out var md) || md.CanInstall;

				if (!canInstall)
					continue; // module skipped

				var moduleBinders = moduleToBinders[moduleName];
				moduleBinders.Sort((a, b2) => rank[a.BinderType].CompareTo(rank[b2.BinderType]));

				var entries = new List<BinderPlanEntry>();
				foreach (var b in moduleBinders)
				{
					entries.Add(new BinderPlanEntry(
						b.BinderType, b.Priority,
						new List<Type>(b.BindTargets),
						new List<Type>(b.Dependencies)));
				}

				result.Add(new BinderModulePlan(moduleName, entries));
			}

			foreach (var b in globallyOrdered)
			{
				executionOrder.Add(new BinderPlanEntry(
					b.BinderType, b.Priority,
					new List<Type>(b.BindTargets),
					new List<Type>(b.Dependencies)));
			}

			return new BinderPlan(result, executionOrder);
		}

		private static IEnumerable<BinderDescriptor> ResolveCrossModuleDeps(
			BinderDescriptor binder,
			Dictionary<Type, BinderDescriptor> binderByType,
			List<BinderDescriptor> installedBinders)
		{
			// Global binder sort: honor ALL declared dependencies among installed binders.
			foreach (var dep in binder.Dependencies)
			{
				if (dep == null) continue;

				if (binderByType.TryGetValue(dep, out var descriptor) && installedBinders.Contains(descriptor))
					yield return descriptor;
			}

			// Override edge: an override binder runs after the binder it overrides.
			if (binder.Overrides != null &&
				binderByType.TryGetValue(binder.Overrides, out var overridden) &&
				installedBinders.Contains(overridden))
			{
				yield return overridden;
			}
		}

		private void Execute(BinderPlan plan, IRegistrationContainer container)
		{
			// Index instances once so we don't re-enumerate the source per binder.
			var instancesByType = new Dictionary<Type, IBinder>();
			foreach (var instance in source.GetBinderInstances() ?? Array.Empty<IBinder>())
			{
				if (instance != null)
					instancesByType[instance.GetType()] = instance;
			}

			foreach (var entry in plan.ExecutionOrder)
			{
				try
				{
					IBinder binder = instancesByType.TryGetValue(entry.BinderType, out var existing)
						? existing
						: activator.Create(entry.BinderType);

					binder.Bind(container);
				}
				catch (DIException)
				{
					throw;
				}
				catch (Exception ex)
				{
					throw new BinderExecutionException(
						$"Error executing binder {entry.BinderType.Name}: {ex.Message}", ex);
				}
			}
		}
	}
}
