using System;

using HereticalSolutions.DI.Microsoft.Tests.Fakes;

namespace HereticalSolutions.DI.Microsoft.Tests.Fakes
{
	[Binder(
		priority: 10,
		bindTargets: new[]
		{
			typeof(IMessageBusLike),
			typeof(IBusFactoryLike)
		},
		module: "Messaging.Test")]
	public sealed class MessagingLikeBinder : IBinder
	{
		public readonly Counter PoolCount = new Counter();

		public readonly Counter PublisherCount = new Counter();

		public readonly Counter SubscriptionCount = new Counter();

		public readonly Counter FactoryCount = new Counter();

		public readonly Counter BusCount = new Counter();

		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterInstance<IConfig>(
				new Config(7));

			container.RegisterFactory<IPoolBuilderLike>(
				ctx =>
				{
					PoolCount.Increment();
					return new PoolBuilderLike();
				});

			container.RegisterFactory<IPublisherLike>(
				ctx =>
				{
					PublisherCount.Increment();
					return new PublisherLike(
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<ISubscriptionLike>(
				ctx =>
				{
					SubscriptionCount.Increment();
					return new SubscriptionLike(
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<IBusFactoryLike>(
				ctx =>
				{
					FactoryCount.Increment();
					return new BusFactoryLike(
						ctx.Resolve<IPoolBuilderLike>(),
						ctx.Resolve<IPublisherLike>(),
						ctx.Resolve<ISubscriptionLike>(),
						ctx.Resolve<IConfig>());
				});

			container.RegisterFactory<IMessageBusLike>(
				ctx =>
				{
					BusCount.Increment();
					return ctx.Resolve<IBusFactoryLike>()
						.Build();
				});
		}
	}

	[Binder(
		priority: 30,
		bindTargets: new[]
		{
			typeof(IServiceB)
		},
		module: "Forward.Test")]
	public sealed class ForwardServiceBBinder : IBinder
	{
		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterFactory<IServiceB>(
				ctx => new ServiceB(
					ctx.Resolve<IServiceA>()));
		}
	}

	[Binder(
		priority: 10,
		bindTargets: new[]
		{
			typeof(IServiceA)
		},
		module: "Forward.Test")]
	public sealed class ForwardServiceABinder : IBinder
	{
		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));
		}
	}

	[Binder(
		priority: 5,
		bindTargets: new[]
		{
			typeof(IConfig)
		},
		module: "Forward.Test")]
	public sealed class ForwardConfigBinder : IBinder
	{
		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterInstance<IConfig>(
				new Config(99));
		}
	}

	[Binder(
		priority: 30,
		bindTargets: new[]
		{
			typeof(ITickMarkerLike)
		},
		module: "Tick.Test")]
	public sealed class TickMarkerBinder : IBinder
	{
		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterFactory<ITickMarkerLike>(
				ctx =>
				{
					var bus = ctx.Resolve<ITickBusLike>();
					bus.RegisterMessageType(
						typeof(TickMessageLike));
					return new TickMarkerLike();
				});
		}
	}

	[Binder(
		priority: 20,
		bindTargets: new[]
		{
			typeof(ITickBusLike)
		},
		module: "Tick.Test")]
	public sealed class TickBusBinder : IBinder
	{
		public readonly Counter BusCount = new Counter();

		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterFactory<ITickBusLike>(
				ctx =>
				{
					BusCount.Increment();
					return new TickBusLike();
				});
		}
	}

	[Binder(
		priority: 10,
		bindTargets: new[]
		{
			typeof(IConfig)
		},
		module: "Honest.Test")]
	public sealed class HonestBinder : IBinder
	{
		public void Bind(
			IRegistrationContainer container)
		{
			container.RegisterInstance<IConfig>(
				new Config(1));
		}
	}

	[Binder(
		priority: 10,
		bindTargets: new[]
		{
			typeof(IConfig)
		},
		module: "Dishonest.Test")]
	public sealed class DishonestBinder : IBinder
	{
		public void Bind(
			IRegistrationContainer container)
		{
		}
	}
}