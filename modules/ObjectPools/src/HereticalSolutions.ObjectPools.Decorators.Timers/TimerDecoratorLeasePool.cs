using HereticalSolutions.Logging;
using HereticalSolutions.Synchronization.Time.TimerManagers;

namespace HereticalSolutions.ObjectPools.Decorators.Timers
{
	/// <summary>
	/// Automatically returns a popped lease to the pool after a timeout. On pop,
	/// allocates a timer from the <see cref="ITimerManager"/>, resets it with the
	/// duration (from <see cref="DurationArgument"/> or the default), subscribes the
	/// lease's push to the timer's finish, and starts it. On push, unsubscribes and
	/// frees the timer. A negative duration disables the timer for that pop.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class TimerDecoratorLeasePool<T>
		: ADecoratorLeasePool<T>
	{
		private readonly ITimerManager timerManager;

		private readonly float defaultDuration;

		private readonly ILogger logger;

		public TimerDecoratorLeasePool(
			ILeasePool<T> innerPool,
			ITimerManager timerManager,
			float defaultDuration,
			ILogger logger)
			: base(innerPool)
		{
			this.timerManager = timerManager;
			this.defaultDuration = defaultDuration;
			this.logger = logger;
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			IPoolLease<T> lease,
			IPoolPopArgument[] args)
		{
			if (lease == null || lease.Metadata == null)
			{
				logger?.LogError(
					$"TimerDecoratorLeasePool<{typeof(T).Name}>.OnAfterPop: lease has no metadata.");

				return;
			}

			if (!lease.Metadata.TryGet<IContainsAllocatedTimer>(out var timerMetadata))
			{
				logger?.LogError(
					$"TimerDecoratorLeasePool<{typeof(T).Name}>.OnAfterPop: lease metadata has no IContainsAllocatedTimer.");

				return;
			}

			float duration = defaultDuration;

			if (args != null && args.TryGet<DurationArgument>(out var durationArgument))
				duration = durationArgument.Duration;

			// Negative duration disables the timer for this pop.
			if (duration < 0f)
				return;

			var timerHandle = timerManager.AllocateTimer();

			timerHandle.Timer.Reset(duration);

			timerMetadata.TimerHandle = timerHandle;

			var subscription = timerMetadata.PushToPoolOnTimeoutSubscription;

			if (subscription != null && !subscription.Active)
				subscription.Subscribe(timerHandle.Timer.OnFinish);

			timerHandle.Timer.Start();
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			IPoolLease<T> lease)
		{
			if (lease == null || lease.Metadata == null)
				return;

			if (!lease.Metadata.TryGet<IContainsAllocatedTimer>(out var timerMetadata))
				return;

			var timerHandle = timerMetadata.TimerHandle;

			if (timerHandle == null)
				return;

			var subscription = timerMetadata.PushToPoolOnTimeoutSubscription;

			if (subscription != null && subscription.Active)
				subscription.Unsubscribe();

			timerManager.FreeTimer(timerHandle);

			timerMetadata.TimerHandle = null;
		}
	}
}
