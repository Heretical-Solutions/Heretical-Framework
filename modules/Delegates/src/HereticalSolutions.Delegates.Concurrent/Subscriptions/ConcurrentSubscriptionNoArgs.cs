using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe parameterless subscription. Created via
	/// <c>ISubscriptionFactory</c> (<c>ConcurrentSubscriptionFactory</c>
	/// or the pooled variant); pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	public class ConcurrentSubscriptionNoArgs
		: ConcurrentSubscriptionBase,
		  ISubscriptionNoArgs,
		  IConcurrentSubscription<ConcurrentSubscriptionNoArgs>
	{
		private Action handler;

		private IPool<ConcurrentSubscriptionNoArgs> pool;

		internal ConcurrentSubscriptionNoArgs(
			Action handler,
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
			Action handler,
			IPool<ConcurrentSubscriptionNoArgs> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionNoArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableNoArgs publisher)
		{
			if (publisher == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE TO A NULL PUBLISHER: {GetHashCode()}");

				return false;
			}

			if (publisher is IConcurrentSubscribable<ConcurrentSubscriptionNoArgs> concurrentPublisher)
			{
				return ((IConcurrentSubscription<ConcurrentSubscriptionNoArgs>)this).AttachTo(concurrentPublisher);
			}

			// Foreign publisher (e.g. a plain pinger): hold the
			// subscription lock; the publisher drives the lifecycle through
			// ISubscriptionLifecycle, whose members take this lock
			// (reentrant).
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

				if (currentPublisher is IConcurrentSubscribable<ConcurrentSubscriptionNoArgs> concurrentPublisher)
				{
					return ((IConcurrentSubscription<ConcurrentSubscriptionNoArgs>)this).DetachFrom(concurrentPublisher);
				}

				return ((ISubscribableNoArgs)currentPublisher).Unsubscribe(this);
			}
		}

		#endregion

		#region IInvokableNoArgs

		/// <inheritdoc/>
		public void Invoke()
		{
			handler?.Invoke();
		}

		#endregion

		#region IConcurrentSubscription

		/// <inheritdoc/>
		bool IConcurrentSubscription<ConcurrentSubscriptionNoArgs>.AttachTo(
			IConcurrentSubscribable<ConcurrentSubscriptionNoArgs> publisher)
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
		bool IConcurrentSubscription<ConcurrentSubscriptionNoArgs>.DetachFrom(
			IConcurrentSubscribable<ConcurrentSubscriptionNoArgs> publisher)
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
		void IConcurrentSubscription<ConcurrentSubscriptionNoArgs>.DetachFromUnsubscribeAll(
			IConcurrentSubscribable<ConcurrentSubscriptionNoArgs> publisher)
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
			IPool<ConcurrentSubscriptionNoArgs> currentPool;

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
