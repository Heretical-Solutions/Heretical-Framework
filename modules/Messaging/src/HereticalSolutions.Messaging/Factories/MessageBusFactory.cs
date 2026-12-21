using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Messaging.Factories
{
	/// <summary>
	/// Builds message buses wired with lease message pools and Delegates
	/// publishers/subscriptions. Allocation happens only at construction and
	/// registration; steady-state send/post/deliver produces no GC
	/// allocations after warm-up.
	/// </summary>
	public class MessageBusFactory
		: IMessageBusFactory
	{
		private readonly IRepositoryFactory repositoryFactory;

		private readonly LeaseObjectPoolBuilder<object> messagePoolBuilder;

		private readonly IPublisherFactory publisherFactory;

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly ILoggerResolver loggerResolver;

		public MessageBusFactory(
			IRepositoryFactory repositoryFactory,
			LeaseObjectPoolBuilder<object> messagePoolBuilder,
			IPublisherFactory publisherFactory,
			ISubscriptionFactory subscriptionFactory,
			ILoggerResolver loggerResolver)
		{
			this.repositoryFactory = repositoryFactory;

			this.messagePoolBuilder = messagePoolBuilder;

			this.publisherFactory = publisherFactory;

			this.subscriptionFactory = subscriptionFactory;

			this.loggerResolver = loggerResolver;
		}

		#region IMessageBusFactory

		/// <inheritdoc/>
		public IMessageBus BuildMessageBus()
		{
			var channelFactory = new MessageChannelFactory(
				messagePoolBuilder,
				publisherFactory,
				subscriptionFactory,
				loggerResolver);

			ILogger logger =
				loggerResolver?.GetLogger<MessageBus>();

			return new MessageBus(
				repositoryFactory
					.BuildDictionaryRepository<Type, IMessageChannel>(),
				new Queue<MailboxEntry>(),
				channelFactory,
				subscriptionFactory,
				logger);
		}

		#endregion
	}
}
