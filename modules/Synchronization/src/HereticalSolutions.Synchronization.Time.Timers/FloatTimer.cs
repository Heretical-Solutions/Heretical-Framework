using System;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer driven by float delta values (seconds). Thin facade over
	/// <see cref="ValueTimer{TValue}"/> adding the float-delta synchronization
	/// subscription and DTO capture/restore.
	/// </summary>
	public sealed class FloatTimer
		: ValueTimer<float>,
		  IFloatTimer,
		  ISynchronizationSubscriber,
		  ICleanuppable,
		  IDisposable
	{
		private readonly ISubscription synchronizationSubscription;

		public FloatTimer(
			string id,
			float defaultDuration,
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
				FloatTimerValueMath.Instance,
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
				.BuildSubscriptionSingleArg<float>(
					Synchronize);
		}

		#region ISynchronizationSubscriber

		public ISubscription SynchronizationSubscription =>
			synchronizationSubscription;

		#endregion

		#region Persistence

		/// <summary>
		/// Captures the full mutable state into a serializable DTO.
		/// </summary>
		public FloatTimerDTO CaptureState()
		{
			return new FloatTimerDTO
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
			FloatTimerDTO dto)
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
