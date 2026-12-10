using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Concrete thread-safe two-argument subscription. Created via
	/// <c>ISubscriptionFactory</c>; pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	public class ConcurrentSubscriptionTwoArgs<T1, T2>
		: ConcurrentSubscriptionBase,
		  ISubscriptionTwoArgs<T1, T2>,
		  IConcurrentSubscription<ConcurrentSubscriptionTwoArgs<T1, T2>>
	{
		private Action<T1, T2> handler;

		private IPool<ConcurrentSubscriptionTwoArgs<T1, T2>> pool;

		internal ConcurrentSubscriptionTwoArgs(
			Action<T1, T2> handler,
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
			Action<T1, T2> handler,
			IPool<ConcurrentSubscriptionTwoArgs<T1, T2>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionTwoArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableTwoArgs<T1, T2> publisher)
		{
			if (publisher == null)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE TO A NULL PUBLISHER: {GetHashCode()}");

				return false;
			}

			if (publisher is IConcurrentSubscribable<ConcurrentSubscriptionTwoArgs<T1, T2>> concurrentPublisher)
			{
				return ((IConcurrentSubscription<ConcurrentSubscriptionTwoArgs<T1, T2>>)this).AttachTo(concurrentPublisher);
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

				if (currentPublisher is IConcurrentSubscribable<ConcurrentSubscriptionTwoArgs<T1, T2>> concurrentPublisher)
				{
					return ((IConcurrentSubscription<ConcurrentSubscriptionTwoArgs<T1, T2>>)this).DetachFrom(concurrentPublisher);
				}

				return ((ISubscribableTwoArgs<T1, T2>)currentPublisher).Unsubscribe(this);
			}
		}

		#endregion

		#region IInvokableTwoArgs

		/// <inheritdoc/>
		public void Invoke(
			T1 arg1,
			T2 arg2)
		{
			handler?.Invoke(arg1, arg2);
		}

		#endregion

		#region IConcurrentSubscription

		/// <inheritdoc/>
		bool IConcurrentSubscription<ConcurrentSubscriptionTwoArgs<T1, T2>>.AttachTo(
			IConcurrentSubscribable<ConcurrentSubscriptionTwoArgs<T1, T2>> publisher)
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
		bool IConcurrentSubscription<ConcurrentSubscriptionTwoArgs<T1, T2>>.DetachFrom(
			IConcurrentSubscribable<ConcurrentSubscriptionTwoArgs<T1, T2>> publisher)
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
		void IConcurrentSubscription<ConcurrentSubscriptionTwoArgs<T1, T2>>.DetachFromUnsubscribeAll(
			IConcurrentSubscribable<ConcurrentSubscriptionTwoArgs<T1, T2>> publisher)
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
			IPool<ConcurrentSubscriptionTwoArgs<T1, T2>> currentPool;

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
