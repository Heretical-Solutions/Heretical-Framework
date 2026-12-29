using System;
using System.Collections.Generic;
using System.Text;

using Microsoft.Extensions.DependencyInjection;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Microsoft.Extensions.DependencyInjection backend for the Framework's DI
	/// container contracts (<see cref="IRegistrationContainer"/> and
	/// <see cref="IResolvableContainer"/>). Registration-phase verbs append to a
	/// <see cref="ServiceCollection"/>; <see cref="Build"/> freezes it into a
	/// <see cref="ServiceProvider"/> wrapped by a
	/// <see cref="MicrosoftDiResolvableContainer"/> that implements the
	/// Framework's resolution contracts.
	///
	/// <see cref="RegisterFactory{TInterface}"/> registers a singleton factory
	/// whose delegate receives an <see cref="IResolutionContext"/> that resolves
	/// other registrations lazily at first resolution — including registrations
	/// added after the factory itself — so binders may compose factory chains and
	/// resolve already-registered dependencies inside a registration lambda.
	/// </summary>
	public sealed class MicrosoftDiRegistrationContainer
		: IRegistrationContainer
	{
		private readonly ServiceCollection collection = new ServiceCollection();

		private readonly List<RegistrationRecord> records =
			new List<RegistrationRecord>();

		private readonly List<Type> autoActivatedServices =
			new List<Type>();

		private MicrosoftDiResolvableContainer resolvable;

		/// <summary>True once <see cref="Build"/> has frozen the container.</summary>
		public bool IsBuilt => resolvable != null;

		// ---- Core verbs ----

		/// Registers <c>TImplementation</c> as transient for <c>TInterface</c>:
		/// a new instance is created for every resolution.
		public void RegisterTransient<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			collection.AddTransient(
				typeof(TInterface),
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Transient);
		}

		/// Registers <c>TImplementation</c> as a singleton for <c>TInterface</c>:
		/// one instance per container.
		public void RegisterSingleton<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			collection.AddSingleton(
				typeof(TInterface),
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Singleton);
		}

		/// Registers an existing instance as a singleton under <c>TInterface</c> only.
		/// Throws <see cref="ArgumentNullException"/> for a null instance.
		public void RegisterInstance<TInterface>(
			TInterface instance)
			where TInterface : class
		{
			EnsureNotBuilt();

			if (instance == null)
			{
				throw new ArgumentNullException(
					nameof(instance));
			}

			collection.AddSingleton<TInterface>(instance);

			Record(
				typeof(TInterface),
				instance.GetType(),
				ELifetime.Instance);
		}

		/// Registers a singleton factory for <c>TInterface</c>. The delegate receives an
		/// <see cref="IResolutionContext"/> that resolves other registrations lazily at
		/// first resolution — including registrations added after this call — so factory
		/// chains and forward references compose; the constructed instance is cached. The
		/// delegate is not invoked during registration.
		public void RegisterFactory<TInterface>(
			Func<IResolutionContext, TInterface> factory)
		{
			EnsureNotBuilt();

			if (factory == null)
			{
				throw new ArgumentNullException(
					nameof(factory));
			}

			collection.AddSingleton(
				typeof(TInterface),
				sp => factory(
					new ResolutionContext(sp)));

			Record(
				typeof(TInterface),
				typeof(TInterface),
				ELifetime.Factory);
		}

		// ---- Lifetimes ----

		/// Registers <c>TImplementation</c> as scoped for <c>TInterface</c>: one instance
		/// per resolution scope. Resolving a scoped service from the root provider throws.
		public void RegisterScoped<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			collection.AddScoped(
				typeof(TInterface),
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Scoped);
		}

		// ---- Multi-interface binding ----

		/// Registers one singleton implementation under several service types; every
		/// service shares the single instance. Throws <see cref="ArgumentException"/>
		/// when no services are supplied.
		public void RegisterSingleton<TImplementation>(
			params Type[] services)
			where TImplementation : class
		{
			EnsureNotBuilt();

			if (services == null
				|| services.Length == 0)
			{
				throw new ArgumentException(
					"At least one service is required.",
					nameof(services));
			}

			collection.AddSingleton(typeof(TImplementation));

			Record(
				typeof(TImplementation),
				typeof(TImplementation),
				ELifetime.Singleton);

			foreach (var service in services)
			{
				collection.AddSingleton(
					service,
					sp => sp.GetRequiredService<TImplementation>());

				Record(
					service,
					typeof(TImplementation),
					ELifetime.Singleton);
			}
		}

		/// Registers the implementation as a singleton under its concrete type and every
		/// interface it implements; all service types share the single instance.
		public void RegisterSingletonAsAllInterfaces<TImplementation>()
			where TImplementation : class
		{
			EnsureNotBuilt();

			collection.AddSingleton<TImplementation>();

			Record(
				typeof(TImplementation),
				typeof(TImplementation),
				ELifetime.Singleton);

			foreach (var service in typeof(TImplementation).GetInterfaces())
			{
				collection.AddSingleton(
					service,
					sp => sp.GetRequiredService<TImplementation>());

				Record(
					service,
					typeof(TImplementation),
					ELifetime.Singleton);
			}
		}

		/// Registers an existing instance under its concrete type and every interface it
		/// implements, all sharing the instance. Interfaces in the <c>System</c> namespace
		/// are skipped unless <c>includeInfrastructure</c> is true.
		public void RegisterInstanceAsAllInterfaces<TImplementation>(
			TImplementation instance,
			bool includeInfrastructure = false)
			where TImplementation : class
		{
			EnsureNotBuilt();

			if (instance == null)
			{
				throw new ArgumentNullException(
					nameof(instance));
			}

			collection.AddSingleton<TImplementation>(instance);

			Record(
				typeof(TImplementation),
				instance.GetType(),
				ELifetime.Instance);

			foreach (var service in typeof(TImplementation).GetInterfaces())
			{
				if (!includeInfrastructure
					&& IsInfrastructureInterface(service))
				{
					continue;
				}

				collection.AddSingleton(
					service,
					_ => instance);

				Record(
					service,
					typeof(TImplementation),
					ELifetime.Instance);
			}
		}

		/// Registers the concrete type itself as a singleton.
		public void RegisterSelf<TImplementation>()
			where TImplementation : class
		{
			EnsureNotBuilt();

			collection.AddSingleton<TImplementation>();

			Record(
				typeof(TImplementation),
				typeof(TImplementation),
				ELifetime.Singleton);
		}

		// ---- Keyed ----

		/// Registers a keyed singleton for <c>TInterface</c> under <c>key</c>;
		/// resolution uses the backend's keyed-service lookup.
		public void RegisterKeyedSingleton<TInterface, TImplementation>(
			object key)
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			if (key == null)
			{
				throw new ArgumentNullException(
					nameof(key));
			}

			collection.AddKeyedSingleton(
				typeof(TInterface),
				key,
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Singleton,
				key);
		}

		// ---- Open generics ----

		/// Registers an open generic singleton. Both arguments must be open generic type
		/// definitions; otherwise <see cref="ArgumentException"/> is thrown.
		public void RegisterOpenGenericSingleton(
			Type openService,
			Type openImplementation)
		{
			EnsureNotBuilt();

			if (openService == null
				|| !openService.IsGenericTypeDefinition)
			{
				throw new ArgumentException(
					"Open service must be an open generic type.",
					nameof(openService));
			}

			if (openImplementation == null
				|| !openImplementation.IsGenericTypeDefinition)
			{
				throw new ArgumentException(
					"Open implementation must be an open generic type.",
					nameof(openImplementation));
			}

			collection.AddSingleton(
				openService,
				openImplementation);

			Record(
				openService,
				openImplementation,
				ELifetime.Singleton);
		}

		// ---- Collections ----

		/// Adds another singleton registration for <c>TInterface</c> so
		/// <c>ResolveAll</c> and <c>ResolveEnumerable</c> collect multiple implementations.
		public void RegisterMany<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			collection.AddSingleton(
				typeof(TInterface),
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Collection);
		}

		// ---- Conditional ----

		/// Registers a singleton only when the predicate returns true. Emulated: the
		/// predicate is evaluated once at registration time; a false predicate skips the
		/// registration entirely.
		public void RegisterSingletonWhen<TInterface, TImplementation>(
			Func<IConditionContext, bool> predicate)
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			if (predicate == null)
			{
				throw new ArgumentNullException(
					nameof(predicate));
			}

			if (!predicate(
					new ConditionContext(typeof(TInterface))))
			{
				return;
			}

			collection.AddSingleton(
				typeof(TInterface),
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Conditional);
		}

		// ---- Auto-activation ----

		/// Registers a singleton and constructs it eagerly during <see cref="Build"/>.
		/// Emulated by this backend.
		public void RegisterSingletonAutoActivated<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			collection.AddSingleton(
				typeof(TInterface),
				typeof(TImplementation));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.AutoActivated);

			autoActivatedServices.Add(typeof(TInterface));
		}

		// ---- Scopes ----

		/// Returns a view of the registrations made so far that rejects further
		/// registration; resolution-phase child scopes come from
		/// <see cref="IResolvableContainer.CreateScope"/>.
		public IRegistrationContainer CreateChildScope()
		{
			EnsureNotBuilt();

			return new ChildRegistrationContainer(
				new List<RegistrationRecord>(records));
		}

		// ---- Diagnostics ----

		/// Returns one line per registration: service, implementation, lifetime, and key
		/// when keyed.
		public string DescribeRegistrations()
		{
			var text = new StringBuilder();

			foreach (var record in records)
			{
				text.AppendLine(
					$"{record.Service.FullName} -> {record.Implementation.FullName} [{record.Lifetime}]{(record.Key != null ? $" key={record.Key}" : string.Empty)}");
			}

			return text.ToString();
		}

		// ---- Build ----

		/// Freezes the registrations into a <see cref="ServiceProvider"/> with scope
		/// validation and returns the resolution view; idempotent. Auto-activated
		/// registrations are constructed here.
		public IResolvableContainer Build()
		{
			if (resolvable != null)
			{
				return resolvable;
			}

			var provider = collection.BuildServiceProvider(
				new ServiceProviderOptions
				{
					ValidateScopes = true,
					ValidateOnBuild = false
				});

			foreach (var service in autoActivatedServices)
			{
				_ = provider.GetService(service);
			}

			resolvable = new MicrosoftDiResolvableContainer(
				provider);

			return resolvable;
		}

		// ---- Capabilities ----

		/// Reports this backend's support level for a container feature.
		public EFeatureSupport SupportLevel(
			EContainerFeature feature)
		{
			switch (feature)
			{
				case EContainerFeature.ScopedLifetime:
				case EContainerFeature.KeyedBindings:
				case EContainerFeature.OpenGenerics:
				case EContainerFeature.Collections:
				case EContainerFeature.ChildScopes:
				case EContainerFeature.ScopeOwnedDisposal:
					return EFeatureSupport.Native;

				case EContainerFeature.ConditionalBindings:
				case EContainerFeature.AutoActivation:
					return EFeatureSupport.Emulated;

				default:
					return EFeatureSupport.NotSupported;
			}
		}

		// ---- Internals ----

		private void EnsureNotBuilt()
		{
			if (resolvable != null)
			{
				throw new ContainerPhaseException(
					"Registration is not legal after Build().");
			}
		}

		private static bool IsInfrastructureInterface(
			Type service)
		{
			var ns = service.Namespace;

			return ns != null
				&& (ns == "System"
					|| ns.StartsWith("System.", StringComparison.Ordinal));
		}

		private void Record(
			Type service,
			Type implementation,
			ELifetime lifetime,
			object key = null)
		{
			records.Add(
				new RegistrationRecord(
					service,
					implementation,
					lifetime,
					key));
		}

		private enum ELifetime
		{
			Transient,
			Singleton,
			Instance,
			Factory,
			Scoped,
			Collection,
			Conditional,
			AutoActivated
		}

		private sealed class RegistrationRecord
		{
			public readonly Type Service;

			public readonly Type Implementation;

			public readonly ELifetime Lifetime;

			public readonly object Key;

			public RegistrationRecord(
				Type service,
				Type implementation,
				ELifetime lifetime,
				object key = null)
			{
				Service = service;
				Implementation = implementation;
				Lifetime = lifetime;
				Key = key;
			}
		}

		private sealed class ResolutionContext
			: IResolutionContext
		{
			private readonly IServiceProvider provider;

			public ResolutionContext(
				IServiceProvider provider)
			{
				this.provider = provider;
			}

			public object Resolve(
				Type type)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				var instance = provider.GetService(type);

				if (instance == null)
				{
					throw new ServiceNotRegisteredException(
						$"Service '{type.FullName}' is not registered.");
				}

				return instance;
			}

			public T Resolve<T>()
			{
				return (T)Resolve(
					typeof(T));
			}

			public object ResolveKeyed(
				Type type,
				object key)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				if (key == null)
				{
					throw new ArgumentNullException(
						nameof(key));
				}

				var instance = provider.GetKeyedService(
					type,
					key);

				if (instance == null)
				{
					throw new ServiceNotRegisteredException(
						$"Keyed service '{type.FullName}' with key '{key}' is not registered.");
				}

				return instance;
			}

			public bool TryResolve(
				Type type,
				out object instance)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				instance = provider.GetService(type);

				return instance != null;
			}
		}

		private sealed class ConditionContext
			: IConditionContext
		{
			private readonly Type serviceType;

			public ConditionContext(
				Type serviceType)
			{
				this.serviceType = serviceType;
			}

			public Type ServiceType => serviceType;

			public IReadOnlyDictionary<string, object> Metadata =>
				new Dictionary<string, object>();
		}

		private sealed class ChildRegistrationContainer
			: IRegistrationContainer
		{
			private readonly List<RegistrationRecord> parentRecords;

			public ChildRegistrationContainer(
				List<RegistrationRecord> parentRecords)
			{
				this.parentRecords = parentRecords;
			}

			public EFeatureSupport SupportLevel(
				EContainerFeature feature)
			{
				return EFeatureSupport.Emulated;
			}

			public void RegisterTransient<TInterface, TImplementation>()
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public void RegisterSingleton<TInterface, TImplementation>()
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public void RegisterInstance<TInterface>(
				TInterface instance)
				where TInterface : class
			{
				ThrowCapability();
			}

			public void RegisterFactory<TInterface>(
				Func<IResolutionContext, TInterface> factory)
			{
				ThrowCapability();
			}

			public void RegisterScoped<TInterface, TImplementation>()
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public void RegisterSingleton<TImplementation>(
				params Type[] services)
				where TImplementation : class
			{
				ThrowCapability();
			}

			public void RegisterSingletonAsAllInterfaces<TImplementation>()
				where TImplementation : class
			{
				ThrowCapability();
			}

			public void RegisterInstanceAsAllInterfaces<TImplementation>(
				TImplementation instance,
				bool includeInfrastructure = false)
				where TImplementation : class
			{
				ThrowCapability();
			}

			public void RegisterSelf<TImplementation>()
				where TImplementation : class
			{
				ThrowCapability();
			}

			public void RegisterKeyedSingleton<TInterface, TImplementation>(
				object key)
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public void RegisterOpenGenericSingleton(
				Type openService,
				Type openImplementation)
			{
				ThrowCapability();
			}

			public void RegisterMany<TInterface, TImplementation>()
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public void RegisterSingletonWhen<TInterface, TImplementation>(
				Func<IConditionContext, bool> predicate)
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public void RegisterSingletonAutoActivated<TInterface, TImplementation>()
				where TImplementation : TInterface
			{
				ThrowCapability();
			}

			public IRegistrationContainer CreateChildScope()
			{
				throw new ContainerCapabilityException(
					"Nested child scopes are not supported.");
			}

			public string DescribeRegistrations()
			{
				var text = new StringBuilder();

				foreach (var record in parentRecords)
				{
					text.AppendLine(
						$"[inherited] {record.Service.FullName} -> {record.Implementation.FullName} [{record.Lifetime}]");
				}

				return text.ToString();
			}

			public IResolvableContainer Build()
			{
				throw new ContainerPhaseException(
					"Child scope requires a built parent container.");
			}

			private static void ThrowCapability()
			{
				throw new ContainerCapabilityException(
					"Child scopes inherit parent registrations; additional registration is not supported.");
			}
		}
	}
}