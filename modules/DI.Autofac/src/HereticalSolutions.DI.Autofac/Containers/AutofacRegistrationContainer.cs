using System;
using System.Collections.Generic;
using System.Text;

using Autofac;
using Autofac.Core;
using Autofac.Core.Registration;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Autofac backend for the Framework's DI container contracts
	/// (<see cref="IRegistrationContainer"/> and <see cref="IResolvableContainer"/>).
	/// Registration-phase verbs append to a <see cref="ContainerBuilder"/>;
	/// <see cref="Build"/> freezes it into an Autofac <see cref="IContainer"/> wrapped by
	/// an <see cref="AutofacResolvableContainer"/> that implements the Framework's
	/// resolution contracts.
	///
	/// <see cref="RegisterFactory{TInterface}"/> registers a singleton factory whose
	/// delegate receives an <see cref="IResolutionContext"/> that resolves other
	/// registrations lazily at first resolution — including registrations added after the
	/// factory itself — so binders may compose factory chains and resolve
	/// already-registered dependencies inside a registration lambda.
	/// </summary>
	public sealed class AutofacRegistrationContainer
		: IRegistrationContainer
	{
		private readonly ContainerBuilder builder = new ContainerBuilder();

		private readonly List<RegistrationRecord> records =
			new List<RegistrationRecord>();

		private readonly List<Type> autoActivatedServices =
			new List<Type>();

		private AutofacResolvableContainer resolvable;

		/// <summary>True once <see cref="Build"/> has frozen the container.</summary>
		public bool IsBuilt => resolvable != null;

		// ---- Core verbs ----

		/// Registers <c>TImplementation</c> as transient for <c>TInterface</c>:
		/// a new instance is created for every resolution.
		public void RegisterTransient<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			builder.RegisterType<TImplementation>()
				.As<TInterface>()
				.InstancePerDependency();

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

			builder.RegisterType<TImplementation>()
				.As<TInterface>()
				.SingleInstance();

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

			builder.RegisterInstance(
					instance)
				.As<TInterface>()
				.SingleInstance();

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

			builder.Register(
					c => factory(
						new AutofacResolutionContext(
							c)))
				.As<TInterface>()
				.SingleInstance();

			Record(
				typeof(TInterface),
				typeof(TInterface),
				ELifetime.Factory);
		}

		// ---- Lifetimes ----

		/// Registers <c>TImplementation</c> as scoped for <c>TInterface</c>: one instance
		/// per lifetime scope. Autofac performs no scope validation, so resolving a scoped
		/// service from the root container resolves against the root scope and the
		/// instance is owned by it.
		public void RegisterScoped<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			builder.RegisterType<TImplementation>()
				.As<TInterface>()
				.InstancePerLifetimeScope();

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

			var registration = builder
				.RegisterType<TImplementation>()
				.SingleInstance();

			registration.As(typeof(TImplementation));

			Record(
				typeof(TImplementation),
				typeof(TImplementation),
				ELifetime.Singleton);

			foreach (var service in services)
			{
				registration.As(service);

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

			var registration = builder
				.RegisterType<TImplementation>()
				.SingleInstance();

			registration.As(typeof(TImplementation));

			Record(
				typeof(TImplementation),
				typeof(TImplementation),
				ELifetime.Singleton);

			foreach (var service in typeof(TImplementation).GetInterfaces())
			{
				registration.As(service);

				Record(
					service,
					typeof(TImplementation),
					ELifetime.Singleton);
			}
		}

		/// Registers an existing instance under its concrete type and every interface it
		/// implements, sharing the single instance. Infrastructure interfaces (the
		/// <c>System</c> namespaces) are excluded unless <c>includeInfrastructure</c> is
		/// set. Throws <see cref="ArgumentNullException"/> for a null instance.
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

			var registration = builder
				.RegisterInstance(instance)
				.SingleInstance();

			registration.As(typeof(TImplementation));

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

				registration.As(service);

				Record(
					service,
					typeof(TImplementation),
					ELifetime.Instance);
			}
		}

		/// Registers <c>TImplementation</c> as a singleton under its concrete type only.
		public void RegisterSelf<TImplementation>()
			where TImplementation : class
		{
			EnsureNotBuilt();

			builder.RegisterType<TImplementation>()
				.SingleInstance();

			Record(
				typeof(TImplementation),
				typeof(TImplementation),
				ELifetime.Singleton);
		}

		// ---- Keyed ----

		/// Registers <c>TImplementation</c> as a singleton under <c>TInterface</c> with
		/// the given key; keys are compared via <c>ToString()</c>. Throws
		/// <see cref="ArgumentNullException"/> for a null key.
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

			builder.RegisterType<TImplementation>()
				.Named<TInterface>(
					key.ToString())
				.SingleInstance();

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Singleton,
				key);
		}

		// ---- Open generics ----

		/// Registers an open-generic singleton: <c>openImplementation</c> serves every
		/// closed instantiation of <c>openService</c>. Both arguments must be open
		/// generic type definitions; throws <see cref="ArgumentException"/> otherwise.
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

			builder.RegisterGeneric(
					openImplementation)
				.As(openService)
				.SingleInstance();

			Record(
				openService,
				openImplementation,
				ELifetime.Singleton);
		}

		// ---- Collections ----

		/// Registers <c>TImplementation</c> as an additional singleton for
		/// <c>TInterface</c>; <c>ResolveAll</c>/<c>ResolveEnumerable</c> collect every
		/// registration of the service.
		public void RegisterMany<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			builder.RegisterType<TImplementation>()
				.As<TInterface>()
				.SingleInstance();

			// RegisterMany semantics: the service resolves as a collection of
			// all registered implementations; Autofac's As<TInterface> on
			// multiple registrations already yields IEnumerable<TInterface>.
			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Collection);
		}

		// ---- Conditional ----

		/// Registers <c>TImplementation</c> as a singleton for <c>TInterface</c> only
		/// when <c>predicate</c> accepts a condition context for the service type; the
		/// predicate is evaluated once at registration time and a <c>false</c> result
		/// skips the registration entirely. Throws
		/// <see cref="ArgumentNullException"/> for a null predicate.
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
					new ConditionContext(
						typeof(TInterface))))
			{
				return;
			}

			builder.RegisterType<TImplementation>()
				.As<TInterface>()
				.SingleInstance();

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.Conditional);
		}

		// ---- Auto-activation ----

		/// Registers <c>TImplementation</c> as a singleton for <c>TInterface</c> and
		/// eagerly constructs it during <see cref="Build"/>.
		public void RegisterSingletonAutoActivated<TInterface, TImplementation>()
			where TImplementation : TInterface
		{
			EnsureNotBuilt();

			builder.RegisterType<TImplementation>()
				.As<TInterface>()
				.SingleInstance();

			autoActivatedServices.Add(
				typeof(TInterface));

			Record(
				typeof(TInterface),
				typeof(TImplementation),
				ELifetime.AutoActivated);
		}

		// ---- Child scopes ----

		/// Returns a registration-phase view of a child scope that inherits the parent's
		/// registrations; it rejects further registration and cannot be built.
		public IRegistrationContainer CreateChildScope()
		{
			EnsureNotBuilt();

			return new AutofacChildRegistrationContainer(
				new List<RegistrationRecord>(
					records));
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

		/// Freezes the registrations into an Autofac container and returns the resolution
		/// view; idempotent. Auto-activated registrations are constructed here.
		public IResolvableContainer Build()
		{
			if (resolvable != null)
			{
				return resolvable;
			}

			var container = builder.Build();

			foreach (var service in autoActivatedServices)
			{
				_ = container.Resolve(
					service);
			}

			resolvable = new AutofacResolvableContainer(
				container);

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

		private sealed class AutofacResolutionContext
			: IResolutionContext
		{
			private readonly IComponentContext context;

			public AutofacResolutionContext(
				IComponentContext context)
			{
				this.context = context;
			}

			public object Resolve(
				Type type)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				return context.Resolve(
					type);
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

				return context.ResolveNamed(
					key.ToString(),
					type);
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

				instance = null;

				try
				{
					instance = context.Resolve(
						type);

					return instance != null;
				}
				catch (ComponentNotRegisteredException)
				{
					return false;
				}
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

		private sealed class AutofacChildRegistrationContainer
			: IRegistrationContainer
		{
			private readonly List<RegistrationRecord> parentRecords;

			public AutofacChildRegistrationContainer(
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