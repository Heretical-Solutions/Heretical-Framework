using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe single-argument subscription. Created via
	/// <c>ISubscriptionFactory</c>; pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public class ConcurrentSubscriptionSingleArg<T1>
		: ConcurrentSubscriptionBase,
		  ISubscriptionSingleArg<T1>,
		  IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>>
	{
		private Action<T1> handler;

		private IPool<ConcurrentSubscriptionSingleArg<T1>> pool;

		internal ConcurrentSubscriptionSingleArg(
			Action<T1> handler,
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
			Action<T1> handler,
			IPool<ConcurrentSubscriptionSingleArg<T1>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionSingleArg

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableSingleArg<T1> publisher)
		{
			if (publisher == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE TO A NULL PUBLISHER: {GetHashCode()}");

				return false;
			}

			if (publisher is IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>> concurrentPublisher)
			{
				return ((IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>>)this).AttachTo(concurrentPublisher);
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

				if (currentPublisher is IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>> concurrentPublisher)
				{
					return ((IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>>)this).DetachFrom(concurrentPublisher);
				}

				return ((ISubscribableSingleArg<T1>)currentPublisher).Unsubscribe(this);
			}
		}

		#endregion

		#region IInvokableSingleArg

		/// <inheritdoc/>
		public void Invoke(
			T1 arg)
		{
			handler?.Invoke(arg);
		}

		#endregion

		#region IConcurrentSubscription

		/// <inheritdoc/>
		bool IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>>.AttachTo(
			IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>> publisher)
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
		bool IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>>.DetachFrom(
			IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>> publisher)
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
		void IConcurrentSubscription<ConcurrentSubscriptionSingleArg<T1>>.DetachFromUnsubscribeAll(
			IConcurrentSubscribable<ConcurrentSubscriptionSingleArg<T1>> publisher)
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
			IPool<ConcurrentSubscriptionSingleArg<T1>> currentPool;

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
