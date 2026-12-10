using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Bags;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Concrete async parameterless publisher. Created via
	/// <c>IAsyncPublisherFactory</c>.
	/// </summary>
	/// <remarks>
	/// Publishing copies the invocation list to a pooled snapshot, awaits
	/// each active handler one by one in subscription order, then returns
	/// the snapshot to the pool (even when a handler throws —
	/// <c>try/finally</c>). Not thread-safe — concurrency is the
	/// <c>Delegates.Concurrent</c> module's job.
	/// </remarks>
	public class AsyncPinger
		: IAsyncPinger
	{
		private readonly IBag<IAsyncSubscriptionNoArgs> subscriptionBag;

		private readonly IPool<IBag<IAsyncSubscriptionNoArgs>> contextPool;

		private readonly ILogger logger;

		internal AsyncPinger(
			IBag<IAsyncSubscriptionNoArgs> subscriptionBag,
			IPool<IBag<IAsyncSubscriptionNoArgs>> contextPool,
			ILogger logger)
		{
			this.subscriptionBag = subscriptionBag;

			this.contextPool = contextPool;

			this.logger = logger;
		}

		#region IAsyncSubscribableNoArgs

		/// <inheritdoc/>
		public bool Subscribe(
			IAsyncSubscriptionNoArgs subscription)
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

			// Foreign subscription implementation: no lifecycle control.
			return subscriptionBag.Push(subscription);
		}

		/// <inheritdoc/>
		public bool Unsubscribe(
			IAsyncSubscriptionNoArgs subscription)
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
		public LinkedListEnumerable<IAsyncSubscriptionNoArgs> AllSubscriptions => subscriptionBag.All;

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

		#region IAsyncPublisherNoArgs

		/// <inheritdoc/>
		public async Task PublishAsync(
			AsyncExecutionContext asyncContext)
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

				// Await the handlers from the snapshot one by one in
				// subscription order.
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

					await subscription.InvokeAsync(asyncContext);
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
