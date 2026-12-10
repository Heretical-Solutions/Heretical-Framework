using System;

using HereticalSolutions.Bags;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Concrete three-argument publisher. Created via <c>IPublisherFactory</c>.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	/// <remarks>
	/// Publishing copies the invocation list to a pooled snapshot, invokes the
	/// handlers one by one, then returns the snapshot to the pool (even when a
	/// handler throws — <c>try/finally</c>). Not thread-safe.
	/// </remarks>
	public class BroadcasterThreeArgs<T1, T2, T3>
		: IBroadcasterThreeArgs<T1, T2, T3>
	{
		private readonly IBag<ISubscriptionThreeArgs<T1, T2, T3>> subscriptionBag;

		private readonly IPool<IBag<ISubscriptionThreeArgs<T1, T2, T3>>> contextPool;

		private readonly ILogger logger;

		internal BroadcasterThreeArgs(
			IBag<ISubscriptionThreeArgs<T1, T2, T3>> subscriptionBag,
			IPool<IBag<ISubscriptionThreeArgs<T1, T2, T3>>> contextPool,
			ILogger logger)
		{
			this.subscriptionBag = subscriptionBag;

			this.contextPool = contextPool;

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

			if (subscription is ISubscriptionLifecycle lifecycle)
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
					// A subscription whose attachment failed must not be left
					// stored while inactive: undo the insertion so the
					// publisher's subscription set is exactly as it was before
					// the attempt. The failure still propagates to the caller.
					subscriptionBag.Pop(subscription);

					throw;
				}

				return true;
			}

			// Foreign subscription implementation: no lifecycle control
			// (its Active state is not managed by this publisher).
			return subscriptionBag.Push(subscription);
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

			if (subscription is ISubscriptionLifecycle lifecycle)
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

			return subscriptionBag.Pop(subscription);
		}

		#endregion

		#region ISubscribable

		/// <inheritdoc/>
		public int SubscriptionCount => subscriptionBag.Count;

		/// <inheritdoc/>
		public LinkedListEnumerable<ISubscriptionThreeArgs<T1, T2, T3>> AllSubscriptions => subscriptionBag.All;

		/// <inheritdoc/>
		public void UnsubscribeAll()
		{
			while (subscriptionBag.Count > 0)
			{
				if (!subscriptionBag.Peek(out var subscription))
				{
					break;
				}

				if (!Unsubscribe(subscription))
				{
					// Guarantee termination: force-remove the element and
					// detach it from this publisher.
					subscriptionBag.Pop(subscription);

					if (subscription is ISubscriptionLifecycle lifecycle)
					{
						lifecycle.Detach();
					}
				}
			}

			subscriptionBag.Clear();
		}

		#endregion

		#region IPublisherThreeArgs

		/// <inheritdoc/>
		public void Publish(
			T1 arg1,
			T2 arg2,
			T3 arg3)
		{
			if (subscriptionBag.Count == 0)
			{
				return;
			}

			// Pop the snapshot context out of the pool and copy the
			// invocation list into it.
			var context = contextPool.Pop();

			try
			{
				foreach (var subscription in subscriptionBag.All)
				{
					context.Push(subscription);
				}

				// Invoke the handlers from the snapshot one by one.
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
				// Clean up and return the snapshot to the pool even when a
				// handler throws.
				context.Clear();

				contextPool.Push(context);
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			UnsubscribeAll();

			if (subscriptionBag is ICleanuppable cleanuppableBag)
			{
				cleanuppableBag.Cleanup();
			}

			if (contextPool is ICleanuppable cleanuppablePool)
			{
				cleanuppablePool.Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			UnsubscribeAll();

			if (subscriptionBag is IDisposable disposableBag)
			{
				disposableBag.Dispose();
			}

			if (contextPool is IDisposable disposablePool)
			{
				disposablePool.Dispose();
			}
		}

		#endregion
	}
}
