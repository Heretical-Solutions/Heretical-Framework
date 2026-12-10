using System;

using HereticalSolutions.Bags;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe single-argument publisher. Created via
	/// <c>IPublisherFactory</c> (<see cref="Factories.ConcurrentPublisherFactory"/>).
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	/// <remarks>
	/// Publishing copies the invocation list under the publisher lock,
	/// invokes the handlers outside all locks, and returns the snapshot
	/// under the lock (<c>try/finally</c>). Strict lock ordering:
	/// subscription → publisher.
	/// </remarks>
	public class ConcurrentBroadcasterSingleArg<T1>
		: IBroadcasterSingleArg<T1>,
		  IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>>
	{
		private readonly IBag<ISubscriptionSingleArg<T1>> subscriptionBag;

		private readonly IPool<IBag<ISubscriptionSingleArg<T1>>> contextPool;

		private readonly object lockObject;

		private readonly ILogger logger;

		internal ConcurrentBroadcasterSingleArg(
			IBag<ISubscriptionSingleArg<T1>> subscriptionBag,
			IPool<IBag<ISubscriptionSingleArg<T1>>> contextPool,
			ILogger logger)
		{
			this.subscriptionBag = subscriptionBag;

			this.contextPool = contextPool;

			lockObject = new object();

			this.logger = logger;
		}

		#region ISubscribableSingleArg

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscriptionSingleArg<T1> subscription)
		{
			if (subscription == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE A NULL SUBSCRIPTION: {GetHashCode()}");

				return false;
			}

			if (subscription is IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>> concurrentSubscription)
			{
				return concurrentSubscription.AttachTo(this);
			}

			if (subscription is ISubscriptionLifecycle lifecycle)
			{
				lock (lockObject)
				{
					if (!lifecycle.ValidateAttachment(this))
					{
						return false;
					}

					if (!subscriptionBag.Push(subscription))
					{
						return false;
					}

					try
					{
						lifecycle.Attach(this);
					}
					catch
					{
						// A subscription whose attachment failed must not be
						// left stored while inactive: undo the insertion so the
						// publisher's subscription set is exactly as it was
						// before the attempt. The failure still propagates.
						subscriptionBag.Pop(subscription);

						throw;
					}

					return true;
				}
			}

			lock (lockObject)
			{
				return subscriptionBag.Push(subscription);
			}
		}

		/// <inheritdoc/>
		public bool Unsubscribe(
			ISubscriptionSingleArg<T1> subscription)
		{
			if (subscription == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO UNSUBSCRIBE A NULL SUBSCRIPTION: {GetHashCode()}");

				return false;
			}

			if (subscription is IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>> concurrentSubscription)
			{
				return concurrentSubscription.DetachFrom(this);
			}

			if (subscription is ISubscriptionLifecycle lifecycle)
			{
				lock (lockObject)
				{
					if (!lifecycle.ValidateDetachment(this))
					{
						return false;
					}

					if (!subscriptionBag.Pop(subscription))
					{
						return false;
					}

					lifecycle.Detach();

					return true;
				}
			}

			lock (lockObject)
			{
				return subscriptionBag.Pop(subscription);
			}
		}

		#endregion

		#region IConcurrentSubscribable

		/// <inheritdoc/>
		bool IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>>.SubscribeFromSubscription(
			ConcurrentSubscriptionSingleArg<T1> subscription)
		{
			// Called with the subscription lock already held
			// (ordering: subscription → publisher).
			lock (lockObject)
			{
				if (!subscriptionBag.Push(subscription))
				{
					return false;
				}

				subscription.AttachLocked(this);

				return true;
			}
		}

		/// <inheritdoc/>
		bool IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>>.UnsubscribeFromSubscription(
			ConcurrentSubscriptionSingleArg<T1> subscription)
		{
			lock (lockObject)
			{
				if (!subscriptionBag.Pop(subscription))
				{
					return false;
				}

				subscription.DetachLocked();

				return true;
			}
		}

		#endregion

		#region ISubscribable

		/// <inheritdoc/>
		public int SubscriptionCount
		{
			get
			{
				lock (lockObject)
				{
					return subscriptionBag.Count;
				}
			}
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Consistent only while mutations are quiescent — the publisher lock
		/// is released before the enumeration proceeds.
		/// </remarks>
		public LinkedListEnumerable<ISubscriptionSingleArg<T1>> AllSubscriptions
		{
			get
			{
				lock (lockObject)
				{
					return subscriptionBag.All;
				}
			}
		}

		/// <inheritdoc/>
		public void UnsubscribeAll()
		{
			IBag<ISubscriptionSingleArg<T1>> drain;

			lock (lockObject)
			{
				if (subscriptionBag.Count == 0)
				{
					return;
				}

				drain = contextPool.Pop();

				foreach (var subscription in subscriptionBag.All)
				{
					drain.Push(subscription);
				}

				subscriptionBag.Clear();
			}

			try
			{
				foreach (var subscription in drain.All)
				{
					if (subscription == null)
					{
						continue;
					}

					if (subscription is IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>> concurrentSubscription)
					{
						concurrentSubscription.DetachFromUnsubscribeAll(this);
					}
					else if (subscription is ISubscriptionLifecycle lifecycle)
					{
						lifecycle.Detach();
					}
				}
			}
			finally
			{
				lock (lockObject)
				{
					drain.Clear();

					contextPool.Push(drain);
				}
			}
		}

		#endregion

		#region IPublisherSingleArg

		/// <inheritdoc/>
		public void Publish(
			T1 arg)
		{
			IBag<ISubscriptionSingleArg<T1>> context;

			lock (lockObject)
			{
				if (subscriptionBag.Count == 0)
				{
					return;
				}

				context = contextPool.Pop();

				foreach (var subscription in subscriptionBag.All)
				{
					context.Push(subscription);
				}
			}

			try
			{
				foreach (var subscription in context.All)
				{
					if (subscription == null)
					{
						continue;
					}

					if (!subscription.Active)
					{
						continue;
					}

					subscription.Invoke(arg);
				}
			}
			finally
			{
				lock (lockObject)
				{
					context.Clear();

					contextPool.Push(context);
				}
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			UnsubscribeAll();

			lock (lockObject)
			{
				if (subscriptionBag is ICleanuppable cleanuppableBag)
				{
					cleanuppableBag.Cleanup();
				}

				if (contextPool is ICleanuppable cleanuppablePool)
				{
					cleanuppablePool.Cleanup();
				}
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			UnsubscribeAll();

			lock (lockObject)
			{
				if (subscriptionBag is IDisposable disposableBag)
				{
					disposableBag.Dispose();
				}

				if (contextPool is IDisposable disposablePool)
				{
					disposablePool.Dispose();
				}
			}
		}

		#endregion
	}
}
