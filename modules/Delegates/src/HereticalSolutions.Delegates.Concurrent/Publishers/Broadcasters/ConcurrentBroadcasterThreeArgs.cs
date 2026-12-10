using System;

using HereticalSolutions.Bags;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe three-argument publisher. Created via
	/// <c>IPublisherFactory</c> (<see cref="Factories.ConcurrentPublisherFactory"/>).
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	/// <remarks>
	/// Publishing copies the invocation list under the publisher lock,
	/// invokes the handlers outside all locks, and returns the snapshot
	/// under the lock (<c>try/finally</c>). Strict lock ordering:
	/// subscription → publisher.
	/// </remarks>
	public class ConcurrentBroadcasterThreeArgs<T1, T2, T3>
		: IBroadcasterThreeArgs<T1, T2, T3>,
		  IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>
	{
		private readonly IBag<ISubscriptionThreeArgs<T1, T2, T3>> subscriptionBag;

		private readonly IPool<IBag<ISubscriptionThreeArgs<T1, T2, T3>>> contextPool;

		private readonly object lockObject;

		private readonly ILogger logger;

		internal ConcurrentBroadcasterThreeArgs(
			IBag<ISubscriptionThreeArgs<T1, T2, T3>> subscriptionBag,
			IPool<IBag<ISubscriptionThreeArgs<T1, T2, T3>>> contextPool,
			ILogger logger)
		{
			this.subscriptionBag = subscriptionBag;

			this.contextPool = contextPool;

			lockObject = new object();

			this.logger = logger;
		}

		#region ISubscribableThreeArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscriptionThreeArgs<T1, T2, T3> subscription)
		{
			if (subscription == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE A NULL SUBSCRIPTION: {GetHashCode()}");

				return false;
			}

			if (subscription is IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> concurrentSubscription)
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
			ISubscriptionThreeArgs<T1, T2, T3> subscription)
		{
			if (subscription == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO UNSUBSCRIBE A NULL SUBSCRIPTION: {GetHashCode()}");

				return false;
			}

			if (subscription is IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> concurrentSubscription)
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
		bool IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>.SubscribeFromSubscription(
			ConcurrentSubscriptionThreeArgs<T1, T2, T3> subscription)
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
		bool IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>.UnsubscribeFromSubscription(
			ConcurrentSubscriptionThreeArgs<T1, T2, T3> subscription)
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
		public LinkedListEnumerable<ISubscriptionThreeArgs<T1, T2, T3>> AllSubscriptions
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
			IBag<ISubscriptionThreeArgs<T1, T2, T3>> drain;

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

					if (subscription is IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> concurrentSubscription)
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

		#region IPublisherThreeArgs

		/// <inheritdoc/>
		public void Publish(
			T1 arg1,
			T2 arg2,
			T3 arg3)
		{
			IBag<ISubscriptionThreeArgs<T1, T2, T3>> context;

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

					subscription.Invoke(arg1, arg2, arg3);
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
