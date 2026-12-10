using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Registration-phase container. Resolution is not yet legal.
	/// </summary>
	public interface IRegistrationContainer : ICapabilityProvider
	{
		// ---- Core verbs ----

		void RegisterTransient<TInterface, TImplementation>() where TImplementation : TInterface;
		void RegisterSingleton<TInterface, TImplementation>() where TImplementation : TInterface;
		void RegisterInstance<TInterface>(TInterface instance) where TInterface : class;
		void RegisterFactory<TInterface>(Func<IResolutionContext, TInterface> factory);

		// ---- Lifetimes ----

		void RegisterScoped<TInterface, TImplementation>() where TImplementation : TInterface;

		// ---- Multi-interface binding ----

		void RegisterSingleton<TImplementation>(params Type[] services) where TImplementation : class;
		void RegisterSingletonAsAllInterfaces<TImplementation>() where TImplementation : class;
		void RegisterInstanceAsAllInterfaces<TImplementation>(TImplementation instance, bool includeInfrastructure = false)
			where TImplementation : class;
		void RegisterSelf<TImplementation>() where TImplementation : class;

		// ---- Keyed ----

		void RegisterKeyedSingleton<TInterface, TImplementation>(object key) where TImplementation : TInterface;

		// ---- Open generics ----

		void RegisterOpenGenericSingleton(Type openService, Type openImplementation);

		// ---- Collections ----

		void RegisterMany<TInterface, TImplementation>() where TImplementation : TInterface;

		// ---- Conditional ----

		void RegisterSingletonWhen<TInterface, TImplementation>(Func<IConditionContext, bool> predicate)
			where TImplementation : TInterface;

		// ---- Auto-activation ----

		void RegisterSingletonAutoActivated<TInterface, TImplementation>() where TImplementation : TInterface;

		// ---- Scopes ----

		IRegistrationContainer CreateChildScope();

		// ---- Diagnostics ----

		string DescribeRegistrations();

		// ---- Build ----

		/// <summary>Freezes registration and produces the resolvable container. Idempotent.</summary>
		IResolvableContainer Build();
	}
}
