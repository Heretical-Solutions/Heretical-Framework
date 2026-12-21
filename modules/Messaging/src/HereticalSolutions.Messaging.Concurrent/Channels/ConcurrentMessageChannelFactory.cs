using System;

using HereticalSolutions.Allocations;
using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.Builders;

namespace HereticalSolutions.Messaging.Concurrent
{
	/// <summary>
	/// Thread-safe <see cref="IMessageChannelFactory"/>: guards the stateful
	/// pool builder with a lock and builds each channel's message pool
	/// lock-synchronized (Pop/Push under the pool's synchronization
	/// strategy — including the channel-routed recycling path, see
	/// <see cref="IMessageChannel.RecycleFacade"/>).
	/// The publisher factory injected into the bus factory produces
	/// Delegates.Concurrent broadcasters.
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	internal class ConcurrentMessageChannelFactory
		: IMessageChannelFactory
	{
		private readonly LeaseObjectPoolBuilder<object> messagePoolBuilder;

		private readonly IPublisherFactory publisherFactory;

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly object builderLock;

		public ConcurrentMessageChannelFactory(
			LeaseObjectPoolBuilder<object> messagePoolBuilder,
			IPublisherFactory publisherFactory,
			ISubscriptionFactory subscriptionFactory,
			ILoggerResolver loggerResolver)
		{
			this.messagePoolBuilder = messagePoolBuilder;

			this.publisherFactory = publisherFactory;

			this.subscriptionFactory = subscriptionFactory;

			this.loggerResolver = loggerResolver;

			builderLock = new object();
		}

		#region IMessageChannelFactory

		/// <inheritdoc/>
		public MessageChannel<TMessage> BuildChannel<TMessage>(
			MessagePoolConfiguration configuration,
			Action<TMessage> resetDelegate)
			where TMessage : class
		{
			configuration = configuration.NormalizeOrDefault();

			Func<object> valueAllocationDelegate =
				() => Activator.CreateInstance<TMessage>();

			// The initial amount is resolved (and rule-validated) at
			// registration; the additional amount resolves through the same
			// allocation-context rules on every growth.
			PoolPolicy policy = new PoolPolicyBuilder()
				.WithInitialPopulation(
					AllocationAmount.Fixed(
						configuration.InitialAllocation
							.ResolveInitialAmount()))
				.WithValueInit(EValueInit.EAGER)
				.WithGrowth(
					GrowthRule.Custom(
						currentCapacity =>
							configuration.AdditionalAllocation
								.ResolveAdditionalAmount(
									currentCapacity)))
				.Build(
					isAsync: false,
					isLease: true);

			ILeasePool<object> messagePool;

			// The pool builder is stateful (New → Build cycles) — guard it.
			lock (builderLock)
			{
				messagePool = messagePoolBuilder
					.New()
					// Stack storage: the merged product's no-alloc LIFO pool
					// storage (the Delegates snapshot pools and the
					// ObjectPools zero-alloc tests use it). The linked-list
					// storage allocates a node per push and the packed-array
					// storage leaves its initial-capacity region unfilled;
					// Messaging-observable semantics (sizing, growth amounts,
					// LIFO recycling, lock-synchronized Pop/Push) are
					// preserved by stack storage.
					.WithStorage(EPoolStorageKind.STACK)
					.WithPolicy(policy)
					.WithAllocationDelegate(
						valueAllocationDelegate)
					.WithSyncStrategy(new LockSyncStrategy())
					.Build();
			}

			IBroadcasterSingleArg<TMessage> broadcaster =
				publisherFactory
					.BuildBroadcasterSingleArg<TMessage>();

			ILogger logger =
				loggerResolver?.GetLogger<MessageChannel<TMessage>>();

			return new MessageChannel<TMessage>(
				messagePool,
				broadcaster,
				subscriptionFactory,
				resetDelegate,
				logger);
		}

		#endregion
	}
}
