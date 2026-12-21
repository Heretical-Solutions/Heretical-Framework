using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates.Concurrent.Factories;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.Messaging.Concurrent.Factories;
using HereticalSolutions.Messaging.Factories;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Factories;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Messaging.Tests
{
	/// <summary>
	/// Shared fixture: assembles a real <see cref="MessageBusFactory"/> with
	/// real framework dependencies (no mocks), null logger resolvers
	/// (logging is optional on non-exceptional paths).
	/// </summary>
	internal static class BusFixture
	{
		public static MessageBusFactory CreateBusFactory()
		{
			var repositoryFactory = new RepositoryFactory(
				null);

			var poolCoreFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			var messagePoolBuilder = new LeaseObjectPoolBuilder<object>(
				PoolCoreFactories.Instance,
				LeasePoolFactories.Instance);

			var publisherFactory = new PublisherFactory(
				poolCoreFactory,
				bagFactory,
				null);

			var subscriptionFactory = new SubscriptionFactory(
				null);

			return new MessageBusFactory(
				repositoryFactory,
				messagePoolBuilder,
				publisherFactory,
				subscriptionFactory,
				null);
		}

		public static IMessageBus CreateBus()
		{
			return CreateBusFactory()
				.BuildMessageBus();
		}

		public static ConcurrentMessageBusFactory CreateConcurrentBusFactory()
		{
			var repositoryFactory = new RepositoryFactory(
				null);

			var poolCoreFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			var messagePoolBuilder = new LeaseObjectPoolBuilder<object>(
				PoolCoreFactories.Instance,
				LeasePoolFactories.Instance);

			var concurrentPublisherFactory =
				new ConcurrentPublisherFactory(
					poolCoreFactory,
					bagFactory,
					null);

			var concurrentSubscriptionFactory =
				new ConcurrentSubscriptionFactory(
					null);

			return new ConcurrentMessageBusFactory(
				repositoryFactory,
				messagePoolBuilder,
				concurrentPublisherFactory,
				concurrentSubscriptionFactory,
				null);
		}

		public static IMessageBus CreateConcurrentBus()
		{
			return CreateConcurrentBusFactory()
				.BuildMessageBus();
		}
	}

	public class TestMessage
	{
		public int Value;

		public string Text;
	}

	public class OtherMessage
	{
		public int Value;
	}
}