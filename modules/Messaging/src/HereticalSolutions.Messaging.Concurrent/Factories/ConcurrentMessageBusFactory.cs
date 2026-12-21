using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Concurrent.Factories;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Messaging.Concurrent.Factories
{
	/// <summary>
	/// Builds thread-safe message buses: channels with Delegates.Concurrent
	/// broadcasters and lock-synchronized message pools, a lock-guarded
	/// mailbox, and a thread-safe registration path. Implements
	/// <see cref="IMessageBusFactory"/> — users swap the factory, not the
	/// API.
	/// </summary>
	public class ConcurrentMessageBusFactory
		: IMessageBusFactory
	{
		private readonly IRepositoryFactory repositoryFactory;

		private readonly LeaseObjectPoolBuilder<object> messagePoolBuilder;

		private readonly ConcurrentPublisherFactory concurrentPublisherFactory;

		private readonly ConcurrentSubscriptionFactory concurrentSubscriptionFactory;

		private readonly ILoggerResolver loggerResolver;

		public ConcurrentMessageBusFactory(
			IRepositoryFactory repositoryFactory,
			LeaseObjectPoolBuilder<object> messagePoolBuilder,
			ConcurrentPublisherFactory concurrentPublisherFactory,
			ConcurrentSubscriptionFactory concurrentSubscriptionFactory,
			ILoggerResolver loggerResolver)
		{
			this.repositoryFactory = repositoryFactory;

			this.messagePoolBuilder = messagePoolBuilder;

			this.concurrentPublisherFactory = concurrentPublisherFactory;

			this.concurrentSubscriptionFactory = concurrentSubscriptionFactory;

			this.loggerResolver = loggerResolver;
		}

		#region IMessageBusFactory

		/// <inheritdoc/>
		public IMessageBus BuildMessageBus()
		{
			var channelFactory = new ConcurrentMessageChannelFactory(
				messagePoolBuilder,
				concurrentPublisherFactory,
				concurrentSubscriptionFactory,
				loggerResolver);

			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentMessageBus>();

			return new ConcurrentMessageBus(
				repositoryFactory
					.BuildDictionaryRepository<Type, IMessageChannel>(),
				new Queue<MailboxEntry>(),
				channelFactory,
				concurrentSubscriptionFactory,
				logger,
				new object(),
				new object());
		}

		#endregion
	}
}
