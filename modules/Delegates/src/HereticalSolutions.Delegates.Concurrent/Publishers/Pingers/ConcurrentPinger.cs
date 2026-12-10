using System;

using HereticalSolutions.Bags;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe parameterless publisher. Created via
	/// <c>IPublisherFactory</c> (<see cref="Factories.ConcurrentPublisherFactory"/>).
	/// </summary>
	/// <remarks>
	/// The publisher lock guards the subscription bag and the context pool.
	/// Publishing copies the invocation list under the lock, invokes the
	/// handlers outside all locks, and returns the snapshot under the lock
	/// (<c>try/finally</c>). Lifecycle operations always take the
	/// subscription lock first (strict ordering: subscription → publisher),
	/// so concurrent subscribe/unsubscribe/publish cannot deadlock.
	/// </remarks>
	public class ConcurrentPinger
		: IPinger,
		  IConcurrentSubscribable<ConcurrentSubscriptionNoArgs>
	{
		private readonly IBag<ISubscriptionNoArgs> subscriptionBag;

		private readonly IPool<IBag<ISubscriptionNoArgs>> contextPool;

		private readonly object lockObject;

		private readonly ILogger logger;

		internal ConcurrentPinger(
			IBag<ISubscriptionNoArgs> subscriptionBag,
			IPool<IBag<ISubscriptionNoArgs>> contextPool,
			ILogger logger)
		{
			this.subscriptionBag = subscriptionBag;

			this.contextPool = contextPool;

			lockObject = new object();

			this.logger = logger;
		}

		#region ISubscribableNoArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscriptionNoArgs subscription)
		{
			if (subscription == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE A NULL SUBSCRIPTION: {GetHashCode()}");

				return false;
			}

			if (subscription is IConcurrentSubscription<ConcurrentSubscriptionNoArgs> concurrentSubscription)
			{
				// Route through the subscription: it takes its own lock
				// first (ordering: subscription → publisher).
				return concurrentSubscription.AttachTo(this);
			}

			if (subscription is ISubscriptionLifecycle lifecycle)
			{
				// Plain subscription: drive its (lock-free) lifecycle
				// under the publisher lock.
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

			// Foreign subscription implementation: no lifecycle control.
			lock (lockObject)
			{
				return subscriptionBag.Push(subscription);
			}
		}

		/// <inheritdoc/>
		public bool Unsubscribe(
			ISubscriptionNoArgs subscription)
		{
			if (subscription == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO UNSUBSCRIBE A NULL SUBSCRIPTION: {GetHashCode()}");

				return false;
			}

			if (subscription is IConcurrentSubscription<ConcurrentSubscriptionNoArgs> concurrentSubscription)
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
		bool IConcurrentSubscribable<ConcurrentSubscriptionNoArgs>.SubscribeFromSubscription(
			ConcurrentSubscriptionNoArgs subscription)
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
		bool IConcurrentSubscribable<ConcurrentSubscriptionNoArgs>.UnsubscribeFromSubscription(
			ConcurrentSubscriptionNoArgs subscription)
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
		public LinkedListEnumerable<ISubscriptionNoArgs> AllSubscriptions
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
			IBag<ISubscriptionNoArgs> drain;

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
				// Detach each subscription outside the publisher lock —
				// only the subscription locks are taken here.
				foreach (var subscription in drain.All)
				{
					if (subscription == null)
					{
						continue;
					}

					if (subscription is IConcurrentSubscription<ConcurrentSubscriptionNoArgs> concurrentSubscription)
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

		#region IPublisherNoArgs

		/// <inheritdoc/>
		public void Publish()
		{
			IBag<ISubscriptionNoArgs> context;

			lock (lockObject)
			{
				if (subscriptionBag.Count == 0)
				{
					return;
				}

				// Pop the snapshot context out of the pool and copy the
				// invocation list into it, all under the publisher lock.
				context = contextPool.Pop();

				foreach (var subscription in subscriptionBag.All)
				{
					context.Push(subscription);
				}
			}

			try
			{
				// Invoke the handlers from the snapshot one by one, outside
				// all locks — handlers may freely call any pub/sub API.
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

					subscription.Invoke();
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
