using System;
using System.Linq;

using HereticalSolutions.DI;
using HereticalSolutions.DI.Microsoft.Tests.Fakes;

using NUnit.Framework;

namespace HereticalSolutions.DI.Microsoft.Tests
{
	[TestFixture]
	public class ContainerSurfaceTests
	{
		[Test]
		public void Keyed_ResolvesWithEqualKey()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterKeyedSingleton<IConfig, Config>(
				"primary");

			var resolvable = container.Build();

			var resolved = resolvable.ResolveKeyed<IConfig>(
				"primary");

			Assert.That(
				resolved,
				Is.InstanceOf<Config>());

			var again = resolvable.ResolveKeyed<IConfig>(
				"primary");

			Assert.That(
				again,
				Is.SameAs(resolved));
		}

		[Test]
		public void Keyed_WrongKey_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterKeyedSingleton<IConfig, Config>(
				"primary");

			var resolvable = container.Build();

			Assert.Throws<ServiceNotRegisteredException>(
				() => resolvable.ResolveKeyed<IConfig>(
					"secondary"));
		}

		[Test]
		public void Keyed_NullKey_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Assert.Throws<ArgumentNullException>(
				() => container.RegisterKeyedSingleton<IConfig, Config>(
					null));
		}

		[Test]
		public void OpenGeneric_ResolvesClosedTypes()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterOpenGenericSingleton(
				typeof(IOpenService<>),
				typeof(OpenServiceImpl<>));

			var resolvable = container.Build();

			var forString = resolvable.Resolve<IOpenService<string>>();

			var forInt = resolvable.Resolve<IOpenService<int>>();

			Assert.That(
				forString.Value,
				Is.Null);

			Assert.That(
				forInt.Value,
				Is.EqualTo(0));

			Assert.That(
				forString,
				Is.Not.SameAs(forInt));

			Assert.That(
				resolvable.Resolve<IOpenService<string>>(),
				Is.SameAs(forString));
		}

		[Test]
		public void OpenGeneric_NonOpenArguments_Throw()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Assert.Throws<ArgumentException>(
				() => container.RegisterOpenGenericSingleton(
					typeof(IConfig),
					typeof(OpenServiceImpl<>)));

			Assert.Throws<ArgumentException>(
				() => container.RegisterOpenGenericSingleton(
					typeof(IOpenService<>),
					typeof(Config)));
		}

		[Test]
		public void Collections_RegisterMany_ResolvesAll()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(1));

			container.RegisterMany<IServiceA, ServiceA>();

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));

			var resolvable = container.Build();

			var all = resolvable.ResolveAll<IServiceA>();

			Assert.That(
				all.Count,
				Is.EqualTo(2));

			Assert.That(
				resolvable.ResolveEnumerable<IServiceA>().Count(),
				Is.EqualTo(2));
		}

		[Test]
		public void Collections_SingleRegistration_ResolveAllReturnsOne()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(2));

			container.RegisterSingleton<IServiceA, ServiceA>();

			var resolvable = container.Build();

			Assert.That(
				resolvable.ResolveAll<IServiceA>().Count,
				Is.EqualTo(1));
		}

		[Test]
		public void Collections_NoneRegistered_ResolveAllEmpty()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.That(
				resolvable.ResolveAll<IConfig>(),
				Is.Empty);

			Assert.That(
				resolvable.ResolveEnumerable<IConfig>(),
				Is.Empty);
		}

		[Test]
		public void Conditional_True_Registers()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Type seenServiceType = null;

			container.RegisterSingletonWhen<IServiceA, ServiceA>(
				ctx =>
				{
					seenServiceType = ctx.ServiceType;
					return true;
				});

			container.RegisterInstance<IConfig>(
				new Config(3));

			var resolvable = container.Build();

			Assert.That(
				seenServiceType,
				Is.EqualTo(typeof(IServiceA)));

			Assert.That(
				resolvable.Resolve<IServiceA>(),
				Is.Not.Null);
		}

		[Test]
		public void Conditional_False_DoesNotRegister()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterSingletonWhen<IServiceA, ServiceA>(
				ctx => false);

			var resolvable = container.Build();

			Assert.That(
				resolvable.IsRegistered<IServiceA>(),
				Is.False);

			Assert.Throws<ServiceNotRegisteredException>(
				() => resolvable.Resolve<IServiceA>());
		}

		[Test]
		public void Conditional_NullPredicate_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Assert.Throws<ArgumentNullException>(
				() => container.RegisterSingletonWhen<IServiceA, ServiceA>(
					null));
		}

		[Test]
		public void AutoActivation_ConstructsAtBuild()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var count = new Counter();

			container.RegisterInstance<IConfig>(
				new Config(4));

			container.RegisterSingletonAutoActivated<IServiceA, ServiceA>();

			var factorySeen = 0;

			container.RegisterFactory<IServiceB>(
				ctx =>
				{
					factorySeen++;
					return new ServiceB(
						ctx.Resolve<IServiceA>());
				});

			var resolvable = container.Build();

			Assert.That(
				factorySeen,
				Is.EqualTo(0));

			var service = resolvable.Resolve<IServiceA>();

			Assert.That(
				service,
				Is.Not.Null);

			var again = resolvable.Resolve<IServiceA>();

			Assert.That(
				again,
				Is.SameAs(service));
		}

		[Test]
		public void SingletonAsAllInterfaces_SharedInstance()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterSingletonAsAllInterfaces<MultiFaceService>();

			var resolvable = container.Build();

			var alpha = resolvable.Resolve<IAlpha>();

			var beta = resolvable.Resolve<IBeta>();

			var self = resolvable.Resolve<MultiFaceService>();

			Assert.That(
				alpha,
				Is.SameAs(beta));

			Assert.That(
				alpha,
				Is.SameAs(self));
		}

		[Test]
		public void InstanceAsAllInterfaces_ExcludesInfrastructureByDefault()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var instance = new MultiFaceService();

			container.RegisterInstanceAsAllInterfaces(
				instance,
				false);

			var resolvable = container.Build();

			Assert.That(
				resolvable.IsRegistered<IDisposable>(),
				Is.False);

			Assert.That(
				resolvable.Resolve<IAlpha>(),
				Is.SameAs(instance));

			Assert.That(
				resolvable.Resolve<IBeta>(),
				Is.SameAs(instance));
		}

		[Test]
		public void InstanceAsAllInterfaces_IncludeInfrastructure()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var instance = new MultiFaceService();

			container.RegisterInstanceAsAllInterfaces(
				instance,
				true);

			var resolvable = container.Build();

			Assert.That(
				resolvable.IsRegistered<IDisposable>(),
				Is.True);

			Assert.That(
				resolvable.Resolve<IDisposable>(),
				Is.SameAs(instance));
		}

		[Test]
		public void InstanceAsAllInterfaces_Null_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Assert.Throws<ArgumentNullException>(
				() => container.RegisterInstanceAsAllInterfaces<MultiFaceService>(
					null));
		}

		[Test]
		public void RegisterSelf_ResolvesConcreteSingleton()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterSelf<MultiFaceService>();

			var resolvable = container.Build();

			var first = resolvable.Resolve<MultiFaceService>();

			var second = resolvable.Resolve<MultiFaceService>();

			Assert.That(
				first,
				Is.SameAs(second));
		}

		[Test]
		public void RegisterSingleton_MultiService_SharedInstance()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterSingleton<MultiFaceService>(
				typeof(IAlpha),
				typeof(IBeta));

			var resolvable = container.Build();

			var alpha = resolvable.Resolve<IAlpha>();

			var beta = resolvable.Resolve<IBeta>();

			var self = resolvable.Resolve<MultiFaceService>();

			Assert.That(
				alpha,
				Is.SameAs(beta));

			Assert.That(
				alpha,
				Is.SameAs(self));
		}

		[Test]
		public void RegisterSingleton_MultiService_EmptyOrNull_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Assert.Throws<ArgumentException>(
				() => container.RegisterSingleton<MultiFaceService>(
					new Type[0]));

			Assert.Throws<ArgumentException>(
				() => container.RegisterSingleton<MultiFaceService>(
					(Type[])null));
		}

		[Test]
		public void DescribeRegistrations_ContainsEntries()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterSingleton<IServiceA, ServiceA>();

			container.RegisterFactory<IServiceB>(
				ctx => new ServiceB(
					ctx.Resolve<IServiceA>()));

			container.RegisterInstance<IConfig>(
				new Config(5));

			var text = container.DescribeRegistrations();

			Assert.That(
				text,
				Does.Contain("IServiceA ->"));

			Assert.That(
				text,
				Does.Contain("[Singleton]"));

			Assert.That(
				text,
				Does.Contain("[Factory]"));

			Assert.That(
				text,
				Does.Contain("[Instance]"));
		}

		[Test]
		public void Phase_RegistrationAfterBuild_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.Build();

			Assert.Throws<ContainerPhaseException>(
				() => container.RegisterFactory<IServiceA>(
					ctx => null));

			Assert.Throws<ContainerPhaseException>(
				() => container.RegisterInstance<IConfig>(
					new Config(1)));
		}

		[Test]
		public void Phase_BuildIsIdempotent()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var first = container.Build();

			var second = container.Build();

			Assert.That(
				second,
				Is.SameAs(first));

			Assert.That(
				container.IsBuilt,
				Is.True);
		}

		[Test]
		public void Capability_LevelMapping()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			AssertMapping(container);

			AssertMapping(resolvable);
		}

		private static void AssertMapping(
			ICapabilityProvider container)
		{
			Assert.That(
				container.SupportLevel(
					EContainerFeature.ScopedLifetime),
				Is.EqualTo(EFeatureSupport.Native));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.KeyedBindings),
				Is.EqualTo(EFeatureSupport.Native));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.OpenGenerics),
				Is.EqualTo(EFeatureSupport.Native));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.Collections),
				Is.EqualTo(EFeatureSupport.Native));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.ChildScopes),
				Is.EqualTo(EFeatureSupport.Native));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.ScopeOwnedDisposal),
				Is.EqualTo(EFeatureSupport.Native));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.ConditionalBindings),
				Is.EqualTo(EFeatureSupport.Emulated));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.AutoActivation),
				Is.EqualTo(EFeatureSupport.Emulated));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.ObjectInjection),
				Is.EqualTo(EFeatureSupport.NotSupported));

			Assert.That(
				container.SupportLevel(
					EContainerFeature.Metadata),
				Is.EqualTo(EFeatureSupport.NotSupported));
		}
	}
}
