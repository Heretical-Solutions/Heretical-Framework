using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.Extensions.DependencyInjection;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Resolution-phase wrapper over a built Microsoft.Extensions.DependencyInjection
	/// <see cref="ServiceProvider"/>, implementing the Framework's
	/// <see cref="IResolvableContainer"/> contract.
	///
	/// Resolving an unregistered service throws
	/// <see cref="ServiceNotRegisteredException"/>; <see cref="TryResolve{T}"/>
	/// returns false for it (including when a factory delegate fails to resolve
	/// a missing dependency). Other factory failures propagate.
	/// </summary>
	public sealed class MicrosoftDiResolvableContainer
		: IResolvableContainer
	{
		private readonly ServiceProvider provider;

		/// Wraps a built <see cref="ServiceProvider"/>.
		public MicrosoftDiResolvableContainer(
			ServiceProvider provider)
		{
			this.provider = provider
				?? throw new ArgumentNullException(
					nameof(provider));
		}

		/// Resolves <c>T</c>; throws <see cref="ServiceNotRegisteredException"/> when
		/// no registration produces an instance.
		public T Resolve<T>()
		{
			return (T)Resolve(
				typeof(T));
		}

		/// Resolves the service type; throws
		/// <see cref="ServiceNotRegisteredException"/> when no registration produces
		/// an instance.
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

		/// Resolves when possible. Returns false when the service — or a dependency
		/// resolved inside its factory — is not registered; other factory failures
		/// propagate.
		public bool TryResolve<T>(
			out T instance)
		{
			instance = default;

			try
			{
				instance = (T)Resolve(
					typeof(T));

				return true;
			}
			catch (ServiceNotRegisteredException)
			{
				return false;
			}
		}

		/// True when a registration produces an instance. Probed via <c>GetService</c>:
		/// Microsoft.Extensions.DependencyInjection 10.x removed the <c>IsRegistered</c>
		/// extension, and the probe constructs the service it queries (singleton results
		/// are cached).
		public bool IsRegistered<T>()
		{
			return provider.GetService(
				typeof(T)) != null;
		}

		/// True when a registration produces an instance. Probed via <c>GetService</c>:
		/// Microsoft.Extensions.DependencyInjection 10.x removed the <c>IsRegistered</c>
		/// extension, and the probe constructs the service it queries (singleton results
		/// are cached).
		public bool IsRegistered(
			Type type)
		{
			if (type == null)
			{
				throw new ArgumentNullException(
					nameof(type));
			}

			return provider.GetService(type) != null;
		}

		/// Collects every registration of <c>T</c> (empty when none).
		public IReadOnlyList<T> ResolveAll<T>()
		{
			return provider.GetServices(typeof(T))
				.Cast<T>()
				.ToList();
		}

		/// Resolves the keyed registration; throws
		/// <see cref="ServiceNotRegisteredException"/> when absent.
		public T ResolveKeyed<T>(
			object key)
		{
			if (key == null)
			{
				throw new ArgumentNullException(
					nameof(key));
			}

			var instance = provider.GetKeyedService(
				typeof(T),
				key);

			if (instance == null)
			{
				throw new ServiceNotRegisteredException(
					$"Keyed service '{typeof(T).FullName}' with key '{key}' is not registered.");
			}

			return (T)instance;
		}

		/// Defers resolution until <c>Lazy&lt;T&gt;.Value</c> is first read.
		public Lazy<T> ResolveLazy<T>()
		{
			return new Lazy<T>(
				() => (T)Resolve(
					typeof(T)));
		}

		/// Returns the instance, or null when not registered.
		public T ResolveOptional<T>()
			where T : class
		{
			if (TryResolve<T>(
					out var instance))
			{
				return instance;
			}

			return null;
		}

		/// Enumerates every registration of <c>T</c>.
		public IEnumerable<T> ResolveEnumerable<T>()
		{
			return provider.GetServices(typeof(T))
				.Cast<T>();
		}

		/// Creates a resolution scope; its services are disposed when the scope is
		/// disposed.
		public IScopedResolver CreateScope()
		{
			return new ScopedResolver(
				provider.CreateScope());
		}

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

		private sealed class ScopedResolver
			: IScopedResolver
		{
			private readonly IServiceScope scope;

			public ScopedResolver(
				IServiceScope scope)
			{
				this.scope = scope;
			}

			public T Resolve<T>()
			{
				return (T)Resolve(
					typeof(T));
			}

			public object Resolve(
				Type type)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				var instance = scope.ServiceProvider.GetService(
					type);

				if (instance == null)
				{
					throw new ServiceNotRegisteredException(
						$"Service '{type.FullName}' is not registered.");
				}

				return instance;
			}

			public bool TryResolve<T>(
				out T instance)
			{
				instance = default;

				try
				{
					instance = (T)Resolve(
						typeof(T));

					return true;
				}
				catch (ServiceNotRegisteredException)
				{
					return false;
				}
			}

			public bool IsRegistered<T>()
			{
				return scope.ServiceProvider.GetService(
					typeof(T)) != null;
			}

			public bool IsRegistered(
				Type type)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				return scope.ServiceProvider.GetService(
					type) != null;
			}

			public void Dispose()
			{
				scope.Dispose();
			}
		}
	}
}