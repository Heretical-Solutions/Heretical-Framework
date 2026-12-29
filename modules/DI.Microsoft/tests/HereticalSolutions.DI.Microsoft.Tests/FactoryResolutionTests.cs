using System;

using HereticalSolutions.DI;
using HereticalSolutions.DI.Microsoft.Tests.Fakes;

using NUnit.Framework;

namespace HereticalSolutions.DI.Microsoft.Tests
{
	/// <summary>
	/// Factory-resolution capability: a registration lambda whose factory
	/// delegate receives an IResolutionContext that resolves OTHER registrations
	/// — including ones registered later — plus single-instance and chained
	/// factory semantics (the engine sample / messaging-module patterns).
	/// </summary>
	[TestFixture]
	public class FactoryResolutionTests
	{
		[Test]
		public void Factory_ResolvesInstanceRegisteredSeparately()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var config = new Config(42);

			container.RegisterInstance<IConfig>(config);

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));

			var resolvable = container.Build();

			var service = resolvable.Resolve<IServiceA>();

			Assert.That(
				service.Config,
				Is.SameAs(config));

			Assert.That(
				service.Config.Value,
				Is.EqualTo(42));
		}

		[Test]
		public void Factory_ResolvesFactoryRegisteredDependency()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterFactory<IConfig>(
				ctx => new Config(7));

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));

			container.RegisterFactory<IServiceB>(
				ctx => new ServiceB(
					ctx.Resolve<IServiceA>()));

			var resolvable = container.Build();

			var service = resolvable.Resolve<IServiceB>();

			Assert.That(
				service.Dependency,
				Is.Not.Null);

			Assert.That(
				service.Dependency.Config.Value,
				Is.EqualTo(7));
		}

		[Test]
		public void Factory_ResolvesRegistrationAddedAfterIt()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterFactory<IServiceB>(
				ctx => new ServiceB(
					ctx.Resolve<IServiceA>()));

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));

			container.RegisterInstance<IConfig>(
				new Config(5));

			var resolvable = container.Build();

			var service = resolvable.Resolve<IServiceB>();

			Assert.That(
				service.Dependency.Config.Value,
				Is.EqualTo(5));
		}

		[Test]
		public void Factory_ResolvesSingletonTypeRegistrationAddedAfterIt()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterFactory<IServiceB>(
				ctx => new ServiceB(
					ctx.Resolve<IServiceA>()));

			container.RegisterInstance<IConfig>(
				new Config(11));

			container.RegisterSingleton<IServiceA, ServiceA>();

			var resolvable = container.Build();

			var service = resolvable.Resolve<IServiceB>();

			Assert.That(
				service.Dependency,
				Is.InstanceOf<ServiceA>());

			Assert.That(
				service.Dependency.Config.Value,
				Is.EqualTo(11));
		}

		[Test]
		public void Factory_ResolvesKeyedRegistration()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterKeyedSingleton<IConfig, Config>("primary");

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					(IConfig)ctx.ResolveKeyed(
						typeof(IConfig),
						"primary")));

			var resolvable = container.Build();

			var service = resolvable.Resolve<IServiceA>();

			Assert.That(
				service.Config,
				Is.InstanceOf<Config>());
		}

		[Test]
		public void SingleInstanceFactory_ResolvesAnotherSingleInstanceExactlyOnce()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var aCount = new Counter();

			var bCount = new Counter();

			container.RegisterInstance<IConfig>(
				new Config(1));

			container.RegisterFactory<IServiceA>(
				ctx =>
				{
					aCount.Increment();

					return new ServiceA(
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<IServiceB>(
				ctx =>
				{
					bCount.Increment();

					return new ServiceB(
						ctx.Resolve<IServiceA>());
				});

			var resolvable = container.Build();

			var first = resolvable.Resolve<IServiceB>();

			var second = resolvable.Resolve<IServiceB>();

			var resolvedA = resolvable.Resolve<IServiceA>();

			Assert.That(
				first,
				Is.SameAs(second));

			Assert.That(
				resolvedA,
				Is.SameAs(first.Dependency));

			Assert.That(
				aCount.Value,
				Is.EqualTo(1));

			Assert.That(
				bCount.Value,
				Is.EqualTo(1));
		}

		[Test]
		public void MarkerFactory_RegistersMessageTypeOnBusExactlyOnce()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var busCount = new Counter();

			container.RegisterFactory<ITickBusLike>(
				ctx =>
				{
					busCount.Increment();
					return new TickBusLike();
				});

			container.RegisterFactory<ITickMarkerLike>(
				ctx =>
				{
					var bus = ctx.Resolve<ITickBusLike>();

					bus.RegisterMessageType(
						typeof(TickMessageLike));

					return new TickMarkerLike();
				});

			var resolvable = container.Build();

			var first = resolvable.Resolve<ITickMarkerLike>();

			var second = resolvable.Resolve<ITickMarkerLike>();

			Assert.That(
				first,
				Is.SameAs(second));

			var bus = resolvable.Resolve<ITickBusLike>();

			Assert.That(
				bus.RegisteredCount,
				Is.EqualTo(1));

			Assert.That(
				busCount.Value,
				Is.EqualTo(1));
		}

		[Test]
		public void ChainedFactories_FiveLinksResolveEachOther()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var counts = new[]
			{
				new Counter(),
				new Counter(),
				new Counter(),
				new Counter(),
				new Counter()
			};

			container.RegisterFactory<IChainLink1>(
				ctx =>
				{
					counts[0].Increment();
					return new ChainLink1();
				});

			container.RegisterFactory<IChainLink2>(
				ctx =>
				{
					counts[1].Increment();
					return new ChainLink2(
						ctx.Resolve<IChainLink1>());
				});

			container.RegisterFactory<IChainLink3>(
				ctx =>
				{
					counts[2].Increment();
					return new ChainLink3(
						ctx.Resolve<IChainLink2>());
				});

			container.RegisterFactory<IChainLink4>(
				ctx =>
				{
					counts[3].Increment();
					return new ChainLink4(
						ctx.Resolve<IChainLink3>());
				});

			container.RegisterFactory<IChainLink5>(
				ctx =>
				{
					counts[4].Increment();
					return new ChainLink5(
						ctx.Resolve<IChainLink4>());
				});

			var resolvable = container.Build();

			var link5 = resolvable.Resolve<IChainLink5>();

			var link2 = resolvable.Resolve<IChainLink2>();

			var link3 = resolvable.Resolve<IChainLink3>();

			Assert.That(
				link5.Depth,
				Is.EqualTo(5));

			Assert.That(
				link5.Previous.Previous.Previous.Previous.Depth,
				Is.EqualTo(1));

			Assert.That(
				link5.Previous.Previous,
				Is.SameAs(link3));

			Assert.That(
				link2.Previous,
				Is.Not.Null);

			var again = resolvable.Resolve<IChainLink5>();

			Assert.That(
				again,
				Is.SameAs(link5));

			foreach (var count in counts)
			{
				Assert.That(
					count.Value,
					Is.EqualTo(1));
			}
		}

		[Test]
		public void MessagingShape_ChainBuildsWholeChainExactlyOnce()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var config = new Config(3);

			var poolCount = new Counter();

			var publisherCount = new Counter();

			var subscriptionCount = new Counter();

			var factoryCount = new Counter();

			var busCount = new Counter();

			container.RegisterInstance<IConfig>(config);

			container.RegisterFactory<IPoolBuilderLike>(
				ctx =>
				{
					poolCount.Increment();
					return new PoolBuilderLike();
				});

			container.RegisterFactory<IPublisherLike>(
				ctx =>
				{
					publisherCount.Increment();
					return new PublisherLike(
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<ISubscriptionLike>(
				ctx =>
				{
					subscriptionCount.Increment();
					return new SubscriptionLike(
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<IBusFactoryLike>(
				ctx =>
				{
					factoryCount.Increment();

					return new BusFactoryLike(
						ctx.Resolve<IPoolBuilderLike>(),
						ctx.Resolve<IPublisherLike>(),
						ctx.Resolve<ISubscriptionLike>(),
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<IMessageBusLike>(
				ctx =>
				{
					busCount.Increment();

					return ctx.Resolve<IBusFactoryLike>()
						.Build();
				});

			var resolvable = container.Build();

			var bus = resolvable.Resolve<IMessageBusLike>();

			var busAgain = resolvable.Resolve<IMessageBusLike>();

			Assert.That(
				bus,
				Is.SameAs(busAgain));

			Assert.That(
				bus.Config,
				Is.SameAs(config));

			Assert.That(
				bus.Publisher.Config,
				Is.SameAs(config));

			Assert.That(
				bus.Subscription.Config,
				Is.SameAs(config));

			Assert.That(
				bus.Pool,
				Is.Not.Null);

			Assert.That(
				poolCount.Value,
				Is.EqualTo(1));

			Assert.That(
				publisherCount.Value,
				Is.EqualTo(1));

			Assert.That(
				subscriptionCount.Value,
				Is.EqualTo(1));

			Assert.That(
				factoryCount.Value,
				Is.EqualTo(1));

			Assert.That(
				busCount.Value,
				Is.EqualTo(1));
		}

		[Test]
		public void Factory_NullFactory_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			Assert.Throws<ArgumentNullException>(
				() => container.RegisterFactory<IServiceA>(
					null));
		}
	}
}