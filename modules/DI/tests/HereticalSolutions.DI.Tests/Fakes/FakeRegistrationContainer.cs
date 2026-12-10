using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Tests.Fakes
{
	/// <summary>Records register calls; throws on resolution (registration phase).</summary>
	public class FakeRegistrationContainer : IRegistrationContainer
	{
		public readonly List<string> Registrations = new List<string>();
		public bool BuildCalled;
		public FakeResolvableContainer Built;

		public EFeatureSupport SupportLevel(EContainerFeature feature) => EFeatureSupport.Native;

		private void Note(string s) => Registrations.Add(s);

		public void RegisterTransient<TInterface, TImplementation>() where TImplementation : TInterface => Note($"T:{typeof(TInterface).Name}");
		public void RegisterSingleton<TInterface, TImplementation>() where TImplementation : TInterface => Note($"S:{typeof(TInterface).Name}");
		public void RegisterInstance<TInterface>(TInterface instance) where TInterface : class => Note($"I:{typeof(TInterface).Name}");
		public void RegisterFactory<TInterface>(Func<IResolutionContext, TInterface> factory) => Note($"F:{typeof(TInterface).Name}");
		public void RegisterScoped<TInterface, TImplementation>() where TImplementation : TInterface => Note($"Sc:{typeof(TInterface).Name}");
		public void RegisterSingleton<TImplementation>(params Type[] services) where TImplementation : class => Note($"S-many:{typeof(TImplementation).Name}");
		public void RegisterSingletonAsAllInterfaces<TImplementation>() where TImplementation : class => Note($"S-all:{typeof(TImplementation).Name}");
		public void RegisterInstanceAsAllInterfaces<TImplementation>(TImplementation instance, bool includeInfrastructure = false) where TImplementation : class => Note($"I-all:{typeof(TImplementation).Name}");
		public void RegisterSelf<TImplementation>() where TImplementation : class => Note($"Self:{typeof(TImplementation).Name}");
		public void RegisterKeyedSingleton<TInterface, TImplementation>(object key) where TImplementation : TInterface => Note($"K:{typeof(TInterface).Name}:{key}");
		public void RegisterOpenGenericSingleton(Type openService, Type openImplementation) => Note($"OG:{openService.Name}");
		public void RegisterMany<TInterface, TImplementation>() where TImplementation : TInterface => Note($"Many:{typeof(TInterface).Name}");
		public void RegisterSingletonWhen<TInterface, TImplementation>(Func<IConditionContext, bool> predicate) where TImplementation : TInterface => Note($"When:{typeof(TInterface).Name}");
		public void RegisterSingletonAutoActivated<TInterface, TImplementation>() where TImplementation : TInterface => Note($"AA:{typeof(TInterface).Name}");
		public IRegistrationContainer CreateChildScope() => new FakeRegistrationContainer();
		public string DescribeRegistrations() => string.Join(";", Registrations);

		public IResolvableContainer Build()
		{
			if (BuildCalled && Built != null) return Built;
			BuildCalled = true;
			Built = new FakeResolvableContainer();
			return Built;
		}
	}
}
