using System;
using System.Collections.Generic;
using System.Linq;

using Autofac;
using Autofac.Core;
using Autofac.Core.Registration;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Resolution-phase view over an Autofac <see cref="IContainer"/> produced by
	/// <see cref="AutofacRegistrationContainer.Build"/>; implements the Framework's
	/// resolution contracts (<see cref="IResolvableContainer"/>).
	///
	/// Resolving an unregistered service throws Autofac's
	/// <see cref="ComponentNotRegisteredException"/>; a factory delegate that fails
	/// surfaces as Autofac's <see cref="DependencyResolutionException"/> wrapper.
	/// <see cref="TryResolve{T}"/> returns false when the service — or a dependency
	/// resolved inside its factory — is not registered; other factory failures
	/// propagate.
	/// </summary>
	public sealed class AutofacResolvableContainer
		: IResolvableContainer
	{
		private readonly IContainer container;

		public AutofacResolvableContainer(
			IContainer container)
		{
			if (container == null)
			{
				throw new ArgumentNullException(
					nameof(container));
			}

			this.container = container;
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

			return container.Resolve(
				type);
		}

		public bool TryResolve<T>(
			out T instance)
		{
			instance = default;

			try
			{
				var resolved = container.Resolve(
					typeof(T));

				if (resolved == null)
				{
					return false;
				}

				instance = (T)resolved;

				return true;
			}
			catch (ComponentNotRegisteredException)
			{
				return false;
			}
			catch (DependencyResolutionException ex)
				when (ex.InnerException
					is ComponentNotRegisteredException)
			{
				return false;
			}
		}

		public T ResolveOptional<T>()
			where T : class
		{
			return TryResolve<T>(
					out var instance)
				? instance
				: null;
		}

		public bool IsRegistered<T>()
		{
			return container.IsRegistered(
				typeof(T));
		}

		public bool IsRegistered(
			Type type)
		{
			if (type == null)
			{
				throw new ArgumentNullException(
					nameof(type));
			}

			return container.IsRegistered(
				type);
		}

		public T ResolveKeyed<T>(
			object key)
		{
			if (key == null)
			{
				throw new ArgumentNullException(
					nameof(key));
			}

			return (T)container.ResolveNamed(
				key.ToString(),
				typeof(T));
		}

		public Lazy<T> ResolveLazy<T>()
		{
			return new Lazy<T>(
				() => (T)container.Resolve(
					typeof(T)));
		}

		public IReadOnlyList<T> ResolveAll<T>()
		{
			if (container.IsRegistered(
					typeof(IEnumerable<T>)))
			{
				return ((IEnumerable<T>)container.Resolve(
						typeof(IEnumerable<T>)))
					.ToList();
			}

			var single = container.ResolveOptional(
				typeof(T));

			return single != null
				? new[] { (T)single }
				: Array.Empty<T>();
		}

		public IEnumerable<T> ResolveEnumerable<T>()
		{
			if (container.IsRegistered(
					typeof(IEnumerable<T>)))
			{
				return (IEnumerable<T>)container.Resolve(
					typeof(IEnumerable<T>));
			}

			var single = container.ResolveOptional(
				typeof(T));

			return single != null
				? new[] { (T)single }
				: Enumerable.Empty<T>();
		}

		public IScopedResolver CreateScope()
		{
			return new AutofacScopedResolver(
				container.BeginLifetimeScope());
		}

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

		private sealed class AutofacScopedResolver
			: IScopedResolver
		{
			private readonly ILifetimeScope scope;

			public AutofacScopedResolver(
				ILifetimeScope scope)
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

				return scope.Resolve(
					type);
			}

			public bool TryResolve<T>(
				out T instance)
			{
				instance = default;

				try
				{
					var resolved = scope.Resolve(
						typeof(T));

					if (resolved == null)
					{
						return false;
					}

					instance = (T)resolved;

					return true;
				}
				catch (ComponentNotRegisteredException)
				{
					return false;
				}
				catch (DependencyResolutionException ex)
					when (ex.InnerException
						is ComponentNotRegisteredException)
				{
					return false;
				}
			}

			public bool IsRegistered<T>()
			{
				return scope.IsRegistered(
					typeof(T));
			}

			public bool IsRegistered(
				Type type)
			{
				if (type == null)
				{
					throw new ArgumentNullException(
						nameof(type));
				}

				return scope.IsRegistered(
					type);
			}

			public void Dispose()
			{
				scope.Dispose();
			}
		}
	}
}