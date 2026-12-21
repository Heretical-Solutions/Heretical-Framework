using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// Pooled, type-routed message bus. Implements
	/// <see cref="IMessageBus"/>; created via
	/// <see cref="IMessageBusFactory"/> (the constructor is internal —
	/// wiring details live behind the factory).
	/// </summary>
	/// <remarks>
	/// Single-threaded. Hot paths (Pop/Send/Post/DeliverMailbox) produce no
	/// GC allocations after warm-up. Messages are recycled after dispatch —
	/// handlers must not retain message references. See the interface
	/// documentation for the full semantics (snapshot delivery, exception
	/// rules, lifecycle).
	/// </remarks>
	public class MessageBus
		: IMessageBus
	{
		// Internal types — accessible to the concurrent variant through
		// this module's friend-assembly link (InternalsVisibleTo).
		// 'internal', NOT 'protected': protected members are part of the
		// public surface and may not expose internal types (CS0050/CS0052).
		internal readonly IRepository<Type, IMessageChannel> channelRegistry;

		internal readonly Queue<MailboxEntry> mailbox;

		internal readonly IMessageChannelFactory channelFactory;

		protected readonly ISubscriptionFactory subscriptionFactory;

		protected readonly ILogger logger;

		internal MessageBus(
			IRepository<Type, IMessageChannel> channelRegistry,
			Queue<MailboxEntry> mailbox,
			IMessageChannelFactory channelFactory,
			ISubscriptionFactory subscriptionFactory,
			ILogger logger)
		{
			this.channelRegistry = channelRegistry;

			this.mailbox = mailbox;

			this.channelFactory = channelFactory;

			this.subscriptionFactory = subscriptionFactory;

			this.logger = logger;
		}

		#region IMessageSender

		#region Pop

		/// <inheritdoc/>
		public virtual MessageLease<TMessage> Pop<TMessage>()
			where TMessage : class
		{
			IMessageChannel channel = GetChannelOrThrow(
				typeof(TMessage));

			var facade = channel.PopFacade();

			return new MessageLease<TMessage>(
				(TMessage)facade.Value,
				facade,
				channel);
		}

		/// <inheritdoc/>
		public virtual MessageLease Pop(
			Type messageType)
		{
			IMessageChannel channel = GetChannelOrThrow(
				messageType);

			var facade = channel.PopFacade();

			return new MessageLease(
				facade.Value,
				facade,
				channel);
		}

		#endregion

		#region Send

		/// <inheritdoc/>
		public virtual void Send<TMessage>(
			MessageLease<TMessage> lease)
			where TMessage : class
		{
			lease.Channel.Deliver(
				lease.Facade);
		}

		/// <inheritdoc/>
		public virtual void Send<TMessage>(
			Action<TMessage> write)
			where TMessage : class
		{
			var lease = Pop<TMessage>();

			try
			{
				write(
					lease.Message);
			}
			catch
			{
				lease.Channel.RecycleFacade(
					lease.Facade);

				throw;
			}

			Send(
				lease);
		}

		/// <inheritdoc/>
		public virtual void Send(
			MessageLease lease)
		{
			lease.Channel.Deliver(
				lease.Facade);
		}

		#endregion

		#region Post

		/// <inheritdoc/>
		public virtual void Post<TMessage>(
			MessageLease<TMessage> lease)
			where TMessage : class
		{
			mailbox.Enqueue(
				new MailboxEntry(
					lease.Channel,
					lease.Facade));
		}

		/// <inheritdoc/>
		public virtual void Post<TMessage>(
			Action<TMessage> write)
			where TMessage : class
		{
			var lease = Pop<TMessage>();

			try
			{
				write(
					lease.Message);
			}
			catch
			{
				lease.Channel.RecycleFacade(
					lease.Facade);

				throw;
			}

			Post(
				lease);
		}

		/// <inheritdoc/>
		public virtual void Post(
			MessageLease lease)
		{
			mailbox.Enqueue(
				new MailboxEntry(
					lease.Channel,
					lease.Facade));
		}

		#endregion

		#endregion

		#region IMessageSubscribable

		/// <inheritdoc/>
		public virtual ISubscriptionSingleArg<TMessage> Subscribe<TMessage>(
			Action<TMessage> handler)
			where TMessage : class
		{
			IMessageChannel<TMessage> channel = GetTypedChannelOrThrow<TMessage>();

			var subscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TMessage>(
						handler);

			channel.SubscribeTyped(
				subscription);

			return subscription;
		}

		/// <inheritdoc/>
		public virtual bool Subscribe<TMessage>(
			ISubscriptionSingleArg<TMessage> subscription)
			where TMessage : class
		{
			if (!channelRegistry.TryGet(
				typeof(TMessage),
				out var channel))
			{
				logger.LogError(
					GetType(),
					$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {typeof(TMessage).Name}");

				return false;
			}

			return ((IMessageChannel<TMessage>)channel)
				.SubscribeTyped(
					subscription);
		}

		/// <inheritdoc/>
		public virtual ISubscription Subscribe(
			Type messageType,
			Delegate handler)
		{
			if (!channelRegistry.TryGet(
				messageType,
				out var channel))
			{
				logger.LogError(
					GetType(),
					$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {messageType.Name}");

				return null;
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
		public virtual bool Unsubscribe<TMessage>(
			ISubscriptionSingleArg<TMessage> subscription)
			where TMessage : class
		{
			if (!channelRegistry.TryGet(
				typeof(TMessage),
				out var channel))
			{
				logger.LogError(
					GetType(),
					$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {typeof(TMessage).Name}");

				return false;
			}

			return ((IMessageChannel<TMessage>)channel)
				.UnsubscribeTyped(
					subscription);
		}

		#endregion

		#region IMessageBus

		#region Registration

		/// <inheritdoc/>
		public virtual void RegisterMessageType<TMessage>(
			MessagePoolConfiguration configuration = default,
			Action<TMessage> resetDelegate = null)
			where TMessage : class
		{
			if (channelRegistry.Has(
				typeof(TMessage)))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"MESSAGE TYPE ALREADY REGISTERED ON THIS BUS: {typeof(TMessage).Name}"));
			}

			var channel = channelFactory.BuildChannel<TMessage>(
				configuration,
				resetDelegate);

			channelRegistry.Add(
				typeof(TMessage),
				channel);
		}

		/// <inheritdoc/>
		public virtual bool UnregisterMessageType<TMessage>()
			where TMessage : class
		{
			if (!channelRegistry.TryGet(
				typeof(TMessage),
				out var channel))
			{
				return false;
			}

			channelRegistry.Remove(
				typeof(TMessage));

			channel.DisposeChannel();

			return true;
		}

		/// <inheritdoc/>
		public virtual bool IsRegistered<TMessage>()
			where TMessage : class
		{
			return channelRegistry.Has(
				typeof(TMessage));
		}

		#endregion

		#region Mailbox

		/// <inheritdoc/>
		public virtual int PendingCount => mailbox.Count;

		/// <inheritdoc/>
		public virtual int DeliverMailbox()
		{
			// Snapshot semantics: entries posted during this delivery
			// (e.g. from a handler) wait for the next call. The queue-empty
			// guard keeps a re-entrant DeliverMailbox from a handler (which
			// drains whatever remains) from making the outer loop dequeue
			// past the end.
			int snapshot = mailbox.Count;

			int delivered = 0;

			for (int i = 0; i < snapshot && mailbox.Count > 0; i++)
			{
				var entry = mailbox.Dequeue();

				// Publishes, then recycles the facade even if a handler
				// throws; the exception propagates and the remaining
				// entries stay queued.
				entry.Channel.Deliver(
					entry.Facade);

				delivered++;
			}

			return delivered;
		}

		#endregion

		#region Lifecycle

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			while (mailbox.Count > 0)
			{
				var entry = mailbox.Dequeue();

				entry.Channel.RecycleFacade(
					entry.Facade);
			}

			foreach (var channel in channelRegistry.Values)
			{
				channel.CleanupChannel();
			}
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			Cleanup();

			foreach (var channel in channelRegistry.Values)
			{
				channel.DisposeChannel();
			}

			if (channelRegistry is IDisposable disposableRegistry)
			{
				disposableRegistry.Dispose();
			}
		}

		#endregion

		#endregion

		#region Validation

		internal IMessageChannel GetChannelOrThrow(
			Type messageType)
		{
			if (!channelRegistry.TryGet(
				messageType,
				out var channel))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"MESSAGE TYPE NOT REGISTERED ON THIS BUS: {messageType.Name}"));
			}

			return channel;
		}

		internal IMessageChannel<TMessage> GetTypedChannelOrThrow<TMessage>()
			where TMessage : class
		{
			return (IMessageChannel<TMessage>)GetChannelOrThrow(
				typeof(TMessage));
		}

		#endregion
	}
}
