using System;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// <see cref="ITickUpdater"/> implementation: toggle gate → accumulator tick →
	/// publish. Holds the concrete <see cref="IPinger"/> — no casts.
	/// </summary>
	public class TickUpdater
		: ITickUpdater,
		  ICleanuppable,
		  IDisposable
	{
		private readonly TickUpdaterDescriptor descriptor;

		private readonly IPinger pinger;

		private readonly ISubscription synchronizationSubscription;

		private readonly ITickTimer accumulator;

		private readonly ILogger logger;

		public TickUpdater(
			TickUpdaterDescriptor descriptor,
			IPinger pinger,
			ISubscriptionFactory subscriptionFactory,
			ITickTimer accumulator,
			ILogger logger = null)
		{
			this.descriptor = descriptor;

			this.pinger = pinger;

			this.accumulator = accumulator;

			this.logger = logger;

			synchronizationSubscription = subscriptionFactory
				.BuildSubscriptionNoArgs(
					Synchronize);

			accumulator?.Reset();

			accumulator?.Start();
		}

		#region ITickUpdater

		#region ISynchronizationProvider

		public void Subscribe(
			ISynchronizable synchronizable)
		{
			if (!(synchronizable is ISynchronizationSubscriber subscriber))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						"SYNCHRONIZABLE IS NOT A SYNCHRONIZATION SUBSCRIBER"));
			}

			pinger.Subscribe(
				(ISubscriptionNoArgs)subscriber.SynchronizationSubscription);
		}

		public void Unsubscribe(
			ISynchronizable synchronizable)
		{
			if (!(synchronizable is ISynchronizationSubscriber subscriber))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						"SYNCHRONIZABLE IS NOT A SYNCHRONIZATION SUBSCRIBER"));
			}

			pinger.Unsubscribe(
				(ISubscriptionNoArgs)subscriber.SynchronizationSubscription);
		}

		public void UnsubscribeAll()
		{
			pinger.UnsubscribeAll();
		}

		#endregion

		#region ISynchronizable

		public void Synchronize()
		{
			if (descriptor.Togglable)
			{
				if (!descriptor.Active)
				{
					return;
				}
			}

			// The accumulator is a typed ITickTimer — no casts.
			accumulator?.Synchronize();

			pinger.Publish();
		}

		#endregion

		#region ISynchronizationSubscriber

		public ISubscription SynchronizationSubscription =>
			synchronizationSubscription;

		#endregion

		public TickUpdaterDescriptor Descriptor => descriptor;

		public ITickTimer Accumulator => accumulator;

		#endregion

		#region ICleanUppable

		public void Cleanup()
		{
			pinger.Cleanup();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			pinger.Dispose();
		}

		#endregion
	}
}
