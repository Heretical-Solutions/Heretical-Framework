using System;

using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// Per-message-type channel: bundles the message pool (closed on
	/// <see cref="object"/>, allocating <typeparamref name="TMessage"/>
	/// instances) and the Delegates broadcaster.
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	/// <typeparam name="TMessage">Message type.</typeparam>
	internal sealed class MessageChannel<TMessage>
		: IMessageChannel<TMessage>
		where TMessage : class
	{
		private readonly ILeasePool<object> messagePool;

		private readonly IBroadcasterSingleArg<TMessage> broadcaster;

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly Action<TMessage> resetDelegate;

		private readonly ILogger logger;

		public MessageChannel(
			ILeasePool<object> messagePool,
			IBroadcasterSingleArg<TMessage> broadcaster,
			ISubscriptionFactory subscriptionFactory,
			Action<TMessage> resetDelegate,
			ILogger logger)
		{
			this.messagePool = messagePool;

			this.broadcaster = broadcaster;

			this.subscriptionFactory = subscriptionFactory;

			this.resetDelegate = resetDelegate;

			this.logger = logger;
		}

		#region IMessageChannel

		/// <inheritdoc/>
		public Type MessageType => typeof(TMessage);

		/// <inheritdoc/>
		public IPoolLease<object> PopFacade()
		{
			var facade = messagePool.Pop();

			resetDelegate?.Invoke(
				(TMessage)facade.Value);

			return facade;
		}

		/// <inheritdoc/>
		public void Deliver(
			IPoolLease<object> facade)
		{
			try
			{
				broadcaster.Publish(
					(TMessage)facade.Value);
			}
			finally
			{
				// Through the pool reference (not facade.Push()) so the
				// concurrent pool's synchronization lock is honored.
				messagePool.Push(
					facade);
			}
		}

		/// <inheritdoc/>
		public void RecycleFacade(
			IPoolLease<object> facade)
		{
			messagePool.Push(
				facade);
		}

		/// <inheritdoc/>
		public bool Subscribe(
			Delegate handler,
			out ISubscription subscription)
		{
			if (!(handler is Action<TMessage> typedHandler))
			{
				subscription = null;

				return false;
			}

			var typedSubscription =
				subscriptionFactory
					.BuildSubscriptionSingleArg<TMessage>(
						typedHandler);

			subscription = typedSubscription;

			return typedSubscription.Subscribe(
				broadcaster);
		}

		/// <inheritdoc/>
		public void CleanupChannel()
		{
			broadcaster.Cleanup();

			if (messagePool is ICleanuppable cleanuppablePool)
			{
				cleanuppablePool.Cleanup();
			}
		}

		/// <inheritdoc/>
		public void DisposeChannel()
		{
			broadcaster.Dispose();

			if (messagePool is IDisposable disposablePool)
			{
				disposablePool.Dispose();
			}
		}

		#endregion

		#region IMessageChannel<TMessage>

		/// <inheritdoc/>
		public bool SubscribeTyped(
			ISubscriptionSingleArg<TMessage> subscription)
		{
			return subscription.Subscribe(
				broadcaster);
		}

		/// <inheritdoc/>
		public bool UnsubscribeTyped(
			ISubscriptionSingleArg<TMessage> subscription)
		{
			return broadcaster.Unsubscribe(
				subscription);
		}

		#endregion
	}
}
