using System;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.Math.Helpers;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// <see cref="ITimeUpdater"/> implementation. Synchronization algorithm per
	/// plans/synchronization_v2_ARCHITECTURE.md §4.3, including the bounded
	/// fixed-step emission cap (ruling 2026-08-02).
	/// </summary>
	/// <remarks>
	/// Holds the concrete <see cref="IBroadcasterSingleArg{TValue}"/> — no
	/// casts into subscribable/synchronizable interfaces anywhere.
	/// </remarks>
	public class TimeUpdater
		: ITimeUpdater,
		  ICleanuppable,
		  IDisposable
	{
		private readonly TimeUpdaterDescriptor descriptor;

		private readonly IBroadcasterSingleArg<float> broadcaster;

		private readonly ISubscription synchronizationSubscription;

		private readonly IFloatTimer accumulator;

		private readonly ILogger logger;

		private float fixedDeltaAccumulator;

		public TimeUpdater(
			TimeUpdaterDescriptor descriptor,
			IBroadcasterSingleArg<float> broadcaster,
			ISubscriptionFactory subscriptionFactory,
			IFloatTimer accumulator,
			ILogger logger = null)
		{
			this.descriptor = descriptor;

			this.broadcaster = broadcaster;

			this.accumulator = accumulator;

			this.logger = logger;

			synchronizationSubscription = subscriptionFactory
				.BuildSubscriptionSingleArg<float>(
					Synchronize);

			fixedDeltaAccumulator = 0f;

			accumulator?.Reset();

			accumulator?.Start();
		}

		#region ITimeUpdater

		#region ISynchronizationWithDeltaProvider

		public void Subscribe(
			ISynchronizableWithDelta<float> synchronizable)
		{
			if (!(synchronizable is ISynchronizationSubscriber subscriber))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						"SYNCHRONIZABLE IS NOT A SYNCHRONIZATION SUBSCRIBER"));
			}

			broadcaster.Subscribe(
				(ISubscriptionSingleArg<float>)subscriber.SynchronizationSubscription);
		}

		public void Unsubscribe(
			ISynchronizableWithDelta<float> synchronizable)
		{
			if (!(synchronizable is ISynchronizationSubscriber subscriber))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						"SYNCHRONIZABLE IS NOT A SYNCHRONIZATION SUBSCRIBER"));
			}

			broadcaster.Unsubscribe(
				(ISubscriptionSingleArg<float>)subscriber.SynchronizationSubscription);
		}

		public void UnsubscribeAll()
		{
			broadcaster.UnsubscribeAll();
		}

		#endregion

		#region ISynchronizableWithDelta

		public void Synchronize(
			float delta)
		{
			if (descriptor.Togglable)
			{
				if (!descriptor.Active)
				{
					return;
				}
			}

			float deltaActual = delta;

			if (descriptor.Scalable)
			{
				deltaActual *= descriptor.Scale;
			}

			if (!descriptor.CanHaveNegativeDelta)
			{
				deltaActual = System.Math.Max(
					0.0f,
					deltaActual);
			}

			// Magnitude gate — V1 compared the raw value, which swallowed every
			// negative delta even with CanHaveNegativeDelta enabled (V1 bug fix).
			if (System.Math.Abs(deltaActual) < MathHelpers.TimeUpdateMagnitudeThresholdSeconds)
			{
				return;
			}

			// The accumulator is a typed IFloatTimer — no casts.
			accumulator?.Synchronize(
				deltaActual);

			if (!descriptor.HasFixedDelta)
			{
				broadcaster.Publish(
					deltaActual);

				return;
			}

			var sign = System.Math.Sign(
				deltaActual);

			fixedDeltaAccumulator += System.Math.Abs(
				deltaActual);

			int maxEmissions = descriptor.MaxEmissionsPerSync;

			int emitted = 0;

			while (fixedDeltaAccumulator >= descriptor.FixedDelta
				&& (maxEmissions <= 0
					|| emitted < maxEmissions))
			{
				fixedDeltaAccumulator -= descriptor.FixedDelta;

				emitted++;

				broadcaster.Publish(
					sign * descriptor.FixedDelta);
			}

			if (fixedDeltaAccumulator >= descriptor.FixedDelta)
			{
				// The bounded cap was hit (ruling 2026-08-02).
				if (descriptor.OverflowPolicy
					== EFixedDeltaOverflowPolicy.DiscardRemainder)
				{
					logger
						?.Prepare(
							GetType(),
							ESeverity.WARNING)
						.Log(
							$"FIXED DELTA OVERFLOW: DISCARDING {fixedDeltaAccumulator} OF UNSIMULATED TIME AT {descriptor.FixedDelta} FIXED DELTA ({descriptor.ID})");

					fixedDeltaAccumulator = 0f;
				}

				// PreserveRemainder: keep the accumulator for subsequent syncs.
			}
		}

		#endregion

		#region ISynchronizationSubscriber

		public ISubscription SynchronizationSubscription =>
			synchronizationSubscription;

		#endregion

		public TimeUpdaterDescriptor Descriptor => descriptor;

		public IFloatTimer Accumulator => accumulator;

		#endregion

		#region ICleanUppable

		public void Cleanup()
		{
			broadcaster.Cleanup();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			broadcaster.Dispose();
		}

		#endregion
	}
}
