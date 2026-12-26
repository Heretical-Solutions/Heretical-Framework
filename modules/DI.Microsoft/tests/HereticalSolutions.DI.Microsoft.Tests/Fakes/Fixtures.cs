using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Microsoft.Tests.Fakes
{
	public sealed class Counter
	{
		public int Value;

		public int Increment()
		{
			Value++;
			return Value;
		}
	}

	public interface IConfig
	{
		int Value { get; }
	}

	public sealed class Config : IConfig
	{
		public int Value { get; }

		public Config()
			: this(0)
		{
		}

		public Config(int value)
		{
			Value = value;
		}
	}

	public interface IServiceA
	{
		IConfig Config { get; }
	}

	public sealed class ServiceA : IServiceA
	{
		public IConfig Config { get; }

		public ServiceA(IConfig config)
		{
			Config = config;
		}
	}

	public interface IServiceB
	{
		IServiceA Dependency { get; }
	}

	public sealed class ServiceB : IServiceB
	{
		public IServiceA Dependency { get; }

		public ServiceB(IServiceA dependency)
		{
			Dependency = dependency;
		}
	}

	public interface IChainLink1
	{
		int Depth { get; }
	}

	public sealed class ChainLink1 : IChainLink1
	{
		public int Depth => 1;
	}

	public interface IChainLink2
	{
		int Depth { get; }

		IChainLink1 Previous { get; }
	}

	public sealed class ChainLink2 : IChainLink2
	{
		public int Depth => 2;

		public IChainLink1 Previous { get; }

		public ChainLink2(IChainLink1 previous)
		{
			Previous = previous;
		}
	}

	public interface IChainLink3
	{
		int Depth { get; }

		IChainLink2 Previous { get; }
	}

	public sealed class ChainLink3 : IChainLink3
	{
		public int Depth => 3;

		public IChainLink2 Previous { get; }

		public ChainLink3(IChainLink2 previous)
		{
			Previous = previous;
		}
	}

	public interface IChainLink4
	{
		int Depth { get; }

		IChainLink3 Previous { get; }
	}

	public sealed class ChainLink4 : IChainLink4
	{
		public int Depth => 4;

		public IChainLink3 Previous { get; }

		public ChainLink4(IChainLink3 previous)
		{
			Previous = previous;
		}
	}

	public interface IChainLink5
	{
		int Depth { get; }

		IChainLink4 Previous { get; }
	}

	public sealed class ChainLink5 : IChainLink5
	{
		public int Depth => 5;

		public IChainLink4 Previous { get; }

		public ChainLink5(IChainLink4 previous)
		{
			Previous = previous;
		}
	}

	public interface IPoolBuilderLike
	{
	}

	public sealed class PoolBuilderLike : IPoolBuilderLike
	{
	}

	public interface IPublisherLike
	{
		IConfig Config { get; }
	}

	public sealed class PublisherLike : IPublisherLike
	{
		public IConfig Config { get; }

		public PublisherLike(IConfig config)
		{
			Config = config;
		}
	}

	public interface ISubscriptionLike
	{
		IConfig Config { get; }
	}

	public sealed class SubscriptionLike : ISubscriptionLike
	{
		public IConfig Config { get; }

		public SubscriptionLike(IConfig config)
		{
			Config = config;
		}
	}

	public interface IBusFactoryLike
	{
		IMessageBusLike Build();
	}

	public sealed class BusFactoryLike : IBusFactoryLike
	{
		public IPoolBuilderLike Pool { get; }

		public IPublisherLike Publisher { get; }

		public ISubscriptionLike Subscription { get; }

		public IConfig Config { get; }

		public BusFactoryLike(
			IPoolBuilderLike pool,
			IPublisherLike publisher,
			ISubscriptionLike subscription,
			IConfig config)
		{
			Pool = pool;
			Publisher = publisher;
			Subscription = subscription;
			Config = config;
		}

		public IMessageBusLike Build()
		{
			return new MessageBusLike(
				Pool,
				Publisher,
				Subscription,
				Config);
		}
	}

	public interface IMessageBusLike
	{
		IPoolBuilderLike Pool { get; }

		IPublisherLike Publisher { get; }

		ISubscriptionLike Subscription { get; }

		IConfig Config { get; }
	}

	public sealed class MessageBusLike : IMessageBusLike
	{
		public IPoolBuilderLike Pool { get; }

		public IPublisherLike Publisher { get; }

		public ISubscriptionLike Subscription { get; }

		public IConfig Config { get; }

		public MessageBusLike(
			IPoolBuilderLike pool,
			IPublisherLike publisher,
			ISubscriptionLike subscription,
			IConfig config)
		{
			Pool = pool;
			Publisher = publisher;
			Subscription = subscription;
			Config = config;
		}
	}

	public interface ITickBusLike
	{
		void RegisterMessageType(Type messageType);

		int RegisteredCount { get; }
	}

	public sealed class TickBusLike : ITickBusLike
	{
		private readonly List<Type> registered =
			new List<Type>();

		public int RegisteredCount => registered.Count;

		public void RegisterMessageType(
			Type messageType)
		{
			registered.Add(messageType);
		}
	}

	public interface ITickMarkerLike
	{
	}

	public sealed class TickMarkerLike : ITickMarkerLike
	{
	}

	public sealed class TickMessageLike
	{
	}

	public interface IOpenService<T>
	{
		T Value { get; }
	}

	public sealed class OpenServiceImpl<T> : IOpenService<T>
	{
		public T Value { get; }

		public OpenServiceImpl()
		{
			Value = default;
		}
	}

	public interface IAlpha
	{
	}

	public interface IBeta
	{
	}

	public class MultiFaceService : IAlpha, IBeta, IDisposable
	{
		public int DisposeCount { get; private set; }

		public void Dispose()
		{
			DisposeCount++;
		}
	}

	public interface IBoom
	{
	}

	public sealed class BoomService : IBoom
	{
		public BoomService()
		{
			throw new InvalidOperationException("boom");
		}
	}
}