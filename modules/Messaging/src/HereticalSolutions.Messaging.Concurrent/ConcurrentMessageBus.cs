using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.Messaging.Concurrent
{
	/// <summary>
	/// Thread-safe message bus. Implements the same
	/// <see cref="IMessageBus"/> contracts as the core bus — concurrency is
	/// an implementation detail behind the interface. Created via
	/// <c>ConcurrentMessageBusFactory</c>.
	/// </summary>
	/// <remarks>
	/// Threading model:
	/// <list type="bullet">
	/// <item><c>Send</c> — thread-safe; handlers run on the CALLING thread
	/// (Delegates.Concurrent snapshot publish).</item>
	/// <item><c>Post</c> — thread-safe from any thread (mailbox lock
	/// only).</item>
	/// <item><c>DeliverMailbox</c> — call on ONE owner thread; dequeues
	/// under the mailbox lock and publishes OUTSIDE it (handlers may
	/// re-post freely).</item>
	/// <item><c>Subscribe</c>/<c>Unsubscribe</c> — thread-safe
	/// (Delegates.Concurrent subscription handshake).</item>
	/// <item><c>RegisterMessageType</c> — thread-safe here (unlike the core
	/// bus), but registering a type that is already mid-publish is user
	/// error.</item>
	/// <item><c>Cleanup</c>/<c>Dispose</c> — owner thread, quiescent (no
	/// active producers/consumers), same rule as Delegates.</item>
	/// </list>
	/// Lock ordering: registryLock → mailboxLock → channel-internal locks
	/// (broadcaster, pool synchronization). The mailbox lock is never held
	/// while handlers run; the registry lock is never held while publishing
	/// — no AB-BA cycles by construction.
	/// Reset delegates run OUTSIDE the registry lock (under the channel's
	/// pool lock); they must not call back into this bus.
	/// </remarks>
	public class ConcurrentMessageBus
		: MessageBus
	{
		private readonly object mailboxLock;

		private readonly object registryLock;

		internal ConcurrentMessageBus(
			IRepository<Type, IMessageChannel> channelRegistry,
			Queue<MailboxEntry> mailbox,
			IMessageChannelFactory channelFactory,
			ISubscriptionFactory subscriptionFactory,
			ILogger logger,
			object mailboxLock,
			object registryLock)
			: base(
				channelRegistry,
				mailbox,
				channelFactory,
				subscriptionFactory,
				logger)
		{
			this.mailboxLock = mailboxLock;

			this.registryLock = registryLock;
		}

		#region Pop

		/// <inheritdoc/>
		public override MessageLease<TMessage> Pop<TMessage>()
		{
			IMessageChannel channel;

			lock (registryLock)
			{
				channel = GetChannelOrThrow(
					typeof(TMessage));
			}

			// The channel's pool is lock-synchronized — Pop (and the
			// reset delegate) run outside the registry lock.
			var facade = channel.PopFacade();

			return new MessageLease<TMessage>(
				(TMessage)facade.Value,
				facade,
				channel);
		}

		/// <inheritdoc/>
		public override MessageLease Pop(
			Type messageType)
		{
			IMessageChannel channel;

			lock (registryLock)
			{
				channel = GetChannelOrThrow(
					messageType);
			}

			var facade = channel.PopFacade();

			return new MessageLease(
				facade.Value,
				facade,
				channel);
		}

		#endregion

		#region Post

		/// <inheritdoc/>
		public override void Post<TMessage>(
			MessageLease<TMessage> lease)
		{
			lock (mailboxLock)
			{
				base.Post(
					lease);
			}
		}

		/// <inheritdoc/>
		public override void Post(
			MessageLease lease)
		{
			lock (mailboxLock)
			{
				base.Post(
					lease);
			}
		}

		#endregion

		#region Subscribe

		/// <inheritdoc/>
		public override ISubscriptionSingleArg<TMessage> Subscribe<TMessage>(
			Action<TMessage> handler)
		{
			IMessageChannel<TMessage> channel;

			lock (registryLock)
			{
				channel = GetTypedChannelOrThrow<TMessage>();
			}

			var subscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TMessage>(
						handler);

			// Delegates.Concurrent handshake — thread-safe on its own.
			channel.SubscribeTyped(
				subscription);

			return subscription;
		}

		/// <inheritdoc/>
		public override bool Subscribe<TMessage>(
			ISubscriptionSingleArg<TMessage> subscription)
		{
			IMessageChannel channel;

			lock (registryLock)
			{
				if (!channelRegistry.TryGet(
					typeof(TMessage),
					out channel))
				{
					logger.LogError(
						GetType(),
						$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {typeof(TMessage).Name}");

					return false;
				}
			}

			return ((IMessageChannel<TMessage>)channel)
				.SubscribeTyped(
					subscription);
		}

		/// <inheritdoc/>
		public override ISubscription Subscribe(
			Type messageType,
			Delegate handler)
		{
			IMessageChannel channel;

			lock (registryLock)
			{
				if (!channelRegistry.TryGet(
					messageType,
					out channel))
				{
					logger.LogError(
						GetType(),
						$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {messageType.Name}");

					return null;
				}
			}

			if (!channel.Subscribe(
				handler,
				out var subscription))
			{
				logger.LogError(
					GetType(),
					$"INVALID HANDLER SIGNATURE FOR MESSAGE TYPE: {messageType.Name}");

				return null;
			}

			return subscription;
		}

		/// <inheritdoc/>
		public override bool Unsubscribe<TMessage>(
			ISubscriptionSingleArg<TMessage> subscription)
		{
			IMessageChannel channel;

			lock (registryLock)
			{
				if (!channelRegistry.TryGet(
					typeof(TMessage),
					out channel))
				{
					logger.LogError(
						GetType(),
						$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {typeof(TMessage).Name}");

					return false;
				}
			}

			return ((IMessageChannel<TMessage>)channel)
				.UnsubscribeTyped(
					subscription);
		}

		#endregion

		#region Registration

		/// <inheritdoc/>
		public override void RegisterMessageType<TMessage>(
			MessagePoolConfiguration configuration = default,
			Action<TMessage> resetDelegate = null)
		{
			lock (registryLock)
			{
				base.RegisterMessageType(
					configuration,
					resetDelegate);
			}
		}

		/// <inheritdoc/>
		public override bool UnregisterMessageType<TMessage>()
		{
			lock (registryLock)
			{
				return base.UnregisterMessageType<TMessage>();
			}
		}

		/// <inheritdoc/>
		public override bool IsRegistered<TMessage>()
		{
			lock (registryLock)
			{
				return base.IsRegistered<TMessage>();
			}
		}

		#endregion

		#region Mailbox

		/// <inheritdoc/>
		public override int PendingCount
		{
			get
			{
				lock (mailboxLock)
				{
					return mailbox.Count;
				}
			}
		}

		/// <inheritdoc/>
		public override int DeliverMailbox()
		{
			int snapshot;

			lock (mailboxLock)
			{
				snapshot = mailbox.Count;
			}

			int delivered = 0;

			for (int i = 0; i < snapshot; i++)
			{
				MailboxEntry entry;

				lock (mailboxLock)
				{
					if (mailbox.Count == 0)
					{
						break;
					}

					entry = mailbox.Dequeue();
				}

				// Publish OUTSIDE the mailbox lock: handlers may re-post,
				// subscribe, or send without deadlocking.
				entry.Channel.Deliver(
					entry.Facade);

				delivered++;
			}

			return delivered;
		}

		#endregion

		#region Lifecycle

		/// <inheritdoc/>
		public override void Cleanup()
		{
			lock (registryLock)
			{
				lock (mailboxLock)
				{
					base.Cleanup();
				}
			}
		}

		/// <inheritdoc/>
		public override void Dispose()
		{
			lock (registryLock)
			{
				lock (mailboxLock)
				{
					base.Dispose();
				}
			}
		}

		#endregion
	}
}
