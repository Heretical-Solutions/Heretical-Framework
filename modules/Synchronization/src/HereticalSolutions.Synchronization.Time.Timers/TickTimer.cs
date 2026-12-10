using System;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer driven by discrete ticks; each synchronization pulse advances it by
	/// one. Thin facade over <see cref="ValueTimer{TValue}"/> adding the no-arg
	/// synchronization subscription and DTO capture/restore.
	/// </summary>
	public sealed class TickTimer
		: ValueTimer<uint>,
		  ITickTimer,
		  ISynchronizable,
		  ISynchronizationSubscriber,
		  ICleanuppable,
		  IDisposable
	{
		private readonly ISubscription synchronizationSubscription;

		public TickTimer(
			string id,
			uint defaultDuration,
			IBroadcasterSingleArg<ITimer> onStart,
			IBroadcasterSingleArg<ITimer> onStartRepeated,
			IBroadcasterSingleArg<ITimer> onPause,
			IBroadcasterSingleArg<ITimer> onResume,
			IBroadcasterSingleArg<ITimer> onFinish,
			IBroadcasterSingleArg<ITimer> onFinishRepeated,
			IBroadcasterSingleArg<ITimer> onAbort,
			ISubscriptionFactory subscriptionFactory)
			: base(
				id,
				UIntTimerValueMath.Instance,
				defaultDuration,
				onStart,
				onStartRepeated,
				onPause,
				onResume,
				onFinish,
				onFinishRepeated,
				onAbort)
		{
			synchronizationSubscription = subscriptionFactory
				.BuildSubscriptionNoArgs(
					Synchronize);
		}

		#region ITickTimer

		public uint TicksElapsed => TimeElapsed;

		#endregion

		#region ISynchronizable

		public void Synchronize()
		{
			Advance(
				1u);
		}

		#endregion

		#region ISynchronizationSubscriber

		public ISubscription SynchronizationSubscription =>
			synchronizationSubscription;

		#endregion

		#region Persistence

		/// <summary>
		/// Captures the full mutable state into a serializable DTO.
		/// </summary>
		public TickTimerDTO CaptureState()
		{
			return new TickTimerDTO
			{
				ID = id,
				State = state,
				CurrentTimeElapsed = currentTimeElapsed,
				Accumulate = accumulate,
				Repeat = repeat,
				FlushTimeElapsedOnRepeat = flushTimeElapsedOnRepeat,
				FireRepeatCallbackOnFinish = fireRepeatCallbackOnFinish,
				CurrentDuration = currentDuration,
				DefaultDuration = defaultDuration,
			};
		}

		/// <summary>
		/// Restores the full mutable state from a DTO. Silent — no events are published.
		/// </summary>
		public void RestoreState(
			TickTimerDTO dto)
		{
			id = dto.ID;

			state = dto.State;

			currentTimeElapsed = dto.CurrentTimeElapsed;

			accumulate = dto.Accumulate;

			repeat = dto.Repeat;

			flushTimeElapsedOnRepeat = dto.FlushTimeElapsedOnRepeat;

			fireRepeatCallbackOnFinish = dto.FireRepeatCallbackOnFinish;

			currentDuration = dto.CurrentDuration;

			// DefaultDuration is readonly (constructor-provided); the DTO field is
			// informational for serialization round-trips.
		}

		#endregion

		#region ICleanUppable

		public new void Cleanup()
		{
			base.Cleanup();

			if (synchronizationSubscription is ICleanuppable)
			{
				(synchronizationSubscription as ICleanuppable).Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public new void Dispose()
		{
			base.Dispose();

			if (synchronizationSubscription is IDisposable)
			{
				(synchronizationSubscription as IDisposable).Dispose();
			}
		}

		#endregion
	}
}
