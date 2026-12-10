using HereticalSolutions.Delegates;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Time.TimerManagers
{
	/// <summary>
	/// <see cref="ITimerHandle"/> implementation. Pooled; rewired on each allocation.
	/// Tracks attachment so that freeing a running timer detaches it from the
	/// manager's updater exactly once.
	/// </summary>
	public class TimerHandle
		: ITimerHandle
	{
		private readonly ISubscription attachOnStartSubscription;

		private readonly ISubscription detachOnFinishSubscription;

		private readonly ISubscription detachOnAbortSubscription;

		public IFloatTimer Timer { get; private set; }

		public ITimerManager Owner { get; private set; }

		public bool IsValid { get; private set; }

		/// <summary>
		/// Whether the timer is currently subscribed to the owner's updater.
		/// </summary>
		public bool Attached { get; private set; }

		public TimerHandle(
			ISubscriptionFactory nonAllocSubscriptionFactory)
		{
			Timer = null;

			Owner = null;

			IsValid = false;

			Attached = false;

			attachOnStartSubscription = nonAllocSubscriptionFactory
				.BuildSubscriptionSingleArg<ITimer>(
					AttachToTimeUpdater);

			detachOnFinishSubscription = nonAllocSubscriptionFactory
				.BuildSubscriptionSingleArg<ITimer>(
					DetachFromTimeUpdater);

			detachOnAbortSubscription = nonAllocSubscriptionFactory
				.BuildSubscriptionSingleArg<ITimer>(
					DetachFromTimeUpdater);
		}

		public void Initialize(
			IFloatTimer timer,
			ITimerManager owner)
		{
			Timer = timer;

			Owner = owner;

			IsValid = true;

			Attached = false;

			Timer.OnStart.Subscribe(
				(ISubscriptionSingleArg<ITimer>)attachOnStartSubscription);

			Timer.OnFinish.Subscribe(
				(ISubscriptionSingleArg<ITimer>)detachOnFinishSubscription);

			Timer.OnAbort.Subscribe(
				(ISubscriptionSingleArg<ITimer>)detachOnAbortSubscription);
		}

		public void Free()
		{
			Owner?.FreeTimer(
				this);
		}

		/// <summary>
		/// Detaches the timer from the updater if it is still attached (e.g. the
		/// timer is freed while running or paused).
		/// </summary>
		public void EnsureDetached()
		{
			if (!Attached
				|| Timer == null
				|| Owner == null)
			{
				return;
			}

			Owner.TimeUpdater.Unsubscribe(
				Timer);

			Attached = false;
		}

		public void Cleanup()
		{
			if (Timer != null)
			{
				if (attachOnStartSubscription.Active)
				{
					Timer.OnStart.Unsubscribe(
						(ISubscriptionSingleArg<ITimer>)attachOnStartSubscription);
				}

				if (detachOnFinishSubscription.Active)
				{
					Timer.OnFinish.Unsubscribe(
						(ISubscriptionSingleArg<ITimer>)detachOnFinishSubscription);
				}

				if (detachOnAbortSubscription.Active)
				{
					Timer.OnAbort.Unsubscribe(
						(ISubscriptionSingleArg<ITimer>)detachOnAbortSubscription);
				}
			}
			else
			{
				if (attachOnStartSubscription.Active)
				{
					attachOnStartSubscription.Unsubscribe();
				}

				if (detachOnFinishSubscription.Active)
				{
					detachOnFinishSubscription.Unsubscribe();
				}

				if (detachOnAbortSubscription.Active)
				{
					detachOnAbortSubscription.Unsubscribe();
				}
			}

			Timer = null;

			Owner = null;

			IsValid = false;

			Attached = false;
		}

		private void AttachToTimeUpdater(
			ITimer timer)
		{
			if (Attached
				|| Timer == null
				|| Owner == null)
			{
				return;
			}

			Owner.TimeUpdater.Subscribe(
				Timer);

			Attached = true;
		}

		private void DetachFromTimeUpdater(
			ITimer timer)
		{
			EnsureDetached();
		}
	}
}
