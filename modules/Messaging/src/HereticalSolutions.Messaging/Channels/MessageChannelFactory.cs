using System;

using HereticalSolutions.Allocations;
using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.Builders;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// Channel construction contract. Lets the bus register message types at
	/// runtime without knowing the wiring details (the concurrent variant
	/// substitutes its own thread-safe implementation).
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	internal interface IMessageChannelFactory
	{
		/// <summary>
		/// Builds the channel for <typeparamref name="TMessage"/>.
		/// </summary>
		MessageChannel<TMessage> BuildChannel<TMessage>(
			MessagePoolConfiguration configuration,
			Action<TMessage> resetDelegate)
			where TMessage : class;
	}

	/// <summary>
	/// Builds per-type channels (message pool + broadcaster). Holds the
	/// pool/publisher construction dependencies so the bus can register
	/// message types at runtime.
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	/// <remarks>
	/// NOT thread-safe: the underlying pool builder is stateful
	/// (New → Build cycles). Registration is a setup-phase operation; the
	/// concurrent variant guards its own factory with a lock.
	/// </remarks>
	internal class MessageChannelFactory
		: IMessageChannelFactory
	{
		private readonly LeaseObjectPoolBuilder<object> messagePoolBuilder;

		private readonly IPublisherFactory publisherFactory;

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly ILoggerResolver loggerResolver;

		public MessageChannelFactory(
			LeaseObjectPoolBuilder<object> messagePoolBuilder,
			IPublisherFactory publisherFactory,
			ISubscriptionFactory subscriptionFactory,
			ILoggerResolver loggerResolver)
		{
			this.messagePoolBuilder = messagePoolBuilder;

			this.publisherFactory = publisherFactory;

			this.subscriptionFactory = subscriptionFactory;

			this.loggerResolver = loggerResolver;
		}

		/// <summary>
		/// Builds the channel for <typeparamref name="TMessage"/>: a lease
		/// pool (closed on <see cref="object"/>, producing
		/// <typeparamref name="TMessage"/> instances via the activator — the
		/// type must have a parameterless constructor) sized per
		/// <paramref name="configuration"/>, plus a Delegates broadcaster.
		/// </summary>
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

			ILeasePool<object> messagePool = messagePoolBuilder
				.New()
				// Stack storage: the merged product's no-alloc LIFO pool
				// storage (the Delegates snapshot pools and the ObjectPools
				// zero-alloc tests use it). The linked-list storage allocates
				// a node per push and the packed-array storage leaves its
				// initial-capacity region unfilled; Messaging-observable
				// semantics (sizing, growth amounts, LIFO recycling, no-alloc
				// steady state) are preserved by stack storage.
				.WithStorage(EPoolStorageKind.STACK)
				.WithPolicy(policy)
				.WithAllocationDelegate(
					valueAllocationDelegate)
				.Build();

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
	}
}
