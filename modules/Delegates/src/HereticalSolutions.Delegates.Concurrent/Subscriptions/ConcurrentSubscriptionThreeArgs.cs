using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe three-argument subscription. Created via
	/// <c>ISubscriptionFactory</c>; pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	public class ConcurrentSubscriptionThreeArgs<T1, T2, T3>
		: ConcurrentSubscriptionBase,
		  ISubscriptionThreeArgs<T1, T2, T3>,
		  IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>
	{
		private Action<T1, T2, T3> handler;

		private IPool<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> pool;

		internal ConcurrentSubscriptionThreeArgs(
			Action<T1, T2, T3> handler,
			ILogger logger)
			: base(logger)
		{
			this.handler = handler;

			pool = null;
		}

		/// <summary>
		/// (Re)binds this instance to a handler and a pool. Called by the
		/// pooled subscription factory on every pool pop.
		/// </summary>
		internal void Initialize(
			Action<T1, T2, T3> handler,
			IPool<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionThreeArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableThreeArgs<T1, T2, T3> publisher)
		{
			if (publisher == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE TO A NULL PUBLISHER: {GetHashCode()}");

				return false;
			}

			if (publisher is IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> concurrentPublisher)
			{
				return ((IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>)this).AttachTo(concurrentPublisher);
			}

			// Foreign publisher: hold the subscription lock; the publisher
			// drives the lifecycle through ISubscriptionLifecycle, whose
			// members take this lock (reentrant).
			lock (LockObject)
			{
				if (ActiveLocked)
				{
					logger.LogError(
						GetType(),
						$"ATTEMPT TO SUBSCRIBE A SUBSCRIPTION THAT IS ALREADY ACTIVE: {GetHashCode()}");

					return false;
				}

				return publisher.Subscribe(this);
			}
		}

		/// <inheritdoc/>
		public override bool Unsubscribe()
		{
			lock (LockObject)
			{
				if (!ActiveLocked)
				{
					return false;
				}

				var currentPublisher = Publisher;

				if (currentPublisher is IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> concurrentPublisher)
				{
					return ((IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>)this).DetachFrom(concurrentPublisher);
				}

				return ((ISubscribableThreeArgs<T1, T2, T3>)currentPublisher).Unsubscribe(this);
			}
		}

		#endregion

		#region IInvokableThreeArgs

		/// <inheritdoc/>
		public void Invoke(
			T1 arg1,
			T2 arg2,
			T3 arg3)
		{
			handler?.Invoke(arg1, arg2, arg3);
		}

		#endregion

		#region IConcurrentSubscription

		/// <inheritdoc/>
		bool IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>.AttachTo(
			IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> publisher)
		{
			lock (LockObject)
			{
				if (!ValidateAttachmentLocked(publisher))
				{
					return false;
				}

				return publisher.SubscribeFromSubscription(this);
			}
		}

		/// <inheritdoc/>
		bool IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>.DetachFrom(
			IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> publisher)
		{
			lock (LockObject)
			{
				if (!ValidateDetachmentLocked(publisher))
				{
					return false;
				}

				return publisher.UnsubscribeFromSubscription(this);
			}
		}

		/// <inheritdoc/>
		void IConcurrentSubscription<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>.DetachFromUnsubscribeAll(
			IConcurrentSubscribable<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> publisher)
		{
			lock (LockObject)
			{
				if (Publisher == publisher)
				{
					DetachLocked();
				}
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public override void Cleanup()
		{
			base.Cleanup();

			ReturnToPool();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public override void Dispose()
		{
			base.Dispose();

			ReturnToPool();
		}

		#endregion

		private void ReturnToPool()
		{
			IPool<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> currentPool;

			lock (LockObject)
			{
				currentPool = pool;

				if (currentPool == null)
				{
					return;
				}

				pool = null;

				handler = null;
			}

			// The pool is lock-synchronized (LockSyncStrategy gives it its own
			// internal monitor) —
			// push outside the subscription lock.
			currentPool.Push(this);
		}
	}
}
