using System;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Math.Helpers;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer backed by wall-clock time (via <see cref="IDateTimeProvider"/>),
	/// persisting across sessions and keeping "ticking" while the application is
	/// closed. All timestamps are UTC.
	/// </summary>
	/// <remarks>
	/// <see cref="StartTimeUtc"/>, <see cref="EstimatedFinishTimeUtc"/>,
	/// <c>SavedProgress</c> and <c>LastTickUtc</c> are separate fields, so
	/// accumulate mode keeps its own progress base independent of the finish
	/// timestamp. <see cref="Finish"/> never modifies timestamps.
	/// Events publish the timer itself as <see cref="ITimer"/>.
	/// </remarks>
	public sealed class WallClockTimer
		: IWallClockTimer,
		  ISynchronizable,
		  ISynchronizationSubscriber,
		  ICleanuppable,
		  IDisposable
	{
		private readonly IDateTimeProvider dateTimeProvider;

		private readonly IBroadcasterSingleArg<ITimer> onStart;

		private readonly IBroadcasterSingleArg<ITimer> onStartRepeated;

		private readonly IBroadcasterSingleArg<ITimer> onPause;

		private readonly IBroadcasterSingleArg<ITimer> onResume;

		private readonly IBroadcasterSingleArg<ITimer> onFinish;

		private readonly IBroadcasterSingleArg<ITimer> onFinishRepeated;

		private readonly IBroadcasterSingleArg<ITimer> onAbort;

		private readonly ISubscription synchronizationSubscription;

		private string id;

		private ETimerState state;

		private DateTime startTimeUtc;

		private DateTime estimatedFinishTimeUtc;

		/// <summary>
		/// Elapsed time frozen at pause (non-accumulate), or the accumulated total
		/// (accumulate mode).
		/// </summary>
		private TimeSpan savedProgress;

		/// <summary>
		/// Accumulate-mode tick base. Separate from EstimatedFinishTimeUtc.
		/// </summary>
		private DateTime lastTickUtc;

		private TimeSpan currentDuration;

		private readonly TimeSpan defaultDuration;

		private bool accumulate;

		private bool repeat;

		private bool flushTimeElapsedOnRepeat;

		private bool fireRepeatCallbackOnFinish;

		public WallClockTimer(
			string id,
			TimeSpan defaultDuration,
			IDateTimeProvider dateTimeProvider,
			IBroadcasterSingleArg<ITimer> onStart,
			IBroadcasterSingleArg<ITimer> onStartRepeated,
			IBroadcasterSingleArg<ITimer> onPause,
			IBroadcasterSingleArg<ITimer> onResume,
			IBroadcasterSingleArg<ITimer> onFinish,
			IBroadcasterSingleArg<ITimer> onFinishRepeated,
			IBroadcasterSingleArg<ITimer> onAbort,
			ISubscriptionFactory subscriptionFactory)
		{
			this.id = id;

			this.defaultDuration = defaultDuration;

			this.dateTimeProvider = dateTimeProvider;

			this.onStart = onStart;

			this.onStartRepeated = onStartRepeated;

			this.onPause = onPause;

			this.onResume = onResume;

			this.onFinish = onFinish;

			this.onFinishRepeated = onFinishRepeated;

			this.onAbort = onAbort;

			state = ETimerState.INACTIVE;

			startTimeUtc = default;

			estimatedFinishTimeUtc = default;

			savedProgress = TimeSpan.Zero;

			lastTickUtc = default;

			currentDuration = defaultDuration;

			accumulate = false;

			repeat = false;

			flushTimeElapsedOnRepeat = false;

			fireRepeatCallbackOnFinish = true;

			synchronizationSubscription = subscriptionFactory
				.BuildSubscriptionNoArgs(
					Synchronize);
		}

		#region ITimer

		public string ID => id;

		public ETimerState State => state;

		public float ProgressNormal
		{
			get
			{
				// Specified semantics: no normalized progress in accumulate mode.
				if (accumulate)
				{
					return 0f;
				}

				if (state == ETimerState.INACTIVE)
				{
					return 0f;
				}

				double durationMilliseconds = currentDuration.TotalMilliseconds;

				if (durationMilliseconds <= 0.0)
				{
					return 0f;
				}

				return ((float)(TimeElapsed.TotalMilliseconds
					/ durationMilliseconds))
					.Clamp(
						0f,
						1f);
			}
		}

		#region Controls

		public bool Accumulate
		{
			get => accumulate;
			set => accumulate = value;
		}

		public bool Repeat
		{
			get => repeat;
			set => repeat = value;
		}

		public bool FlushTimeElapsedOnRepeat
		{
			get => flushTimeElapsedOnRepeat;
			set => flushTimeElapsedOnRepeat = value;
		}

		public bool FireRepeatCallbackOnFinish
		{
			get => fireRepeatCallbackOnFinish;
			set => fireRepeatCallbackOnFinish = value;
		}

		public void Reset()
		{
			ZeroProgress();

			currentDuration = defaultDuration;

			state = ETimerState.INACTIVE;
		}

		public void Start()
		{
			if (state != ETimerState.INACTIVE
				&& state != ETimerState.FINISHED)
			{
				return;
			}

			DateTime now = dateTimeProvider.UtcNow;

			startTimeUtc = now;

			estimatedFinishTimeUtc = now + currentDuration;

			savedProgress = TimeSpan.Zero;

			lastTickUtc = now;

			state = ETimerState.STARTED;

			onStart.Publish(
				this);
		}

		public void Pause()
		{
			if (state != ETimerState.STARTED)
			{
				return;
			}

			// In accumulate mode SavedProgress already holds the elapsed total —
			// this assignment is a no-op there.
			savedProgress = TimeElapsed;

			state = ETimerState.PAUSED;

			onPause.Publish(
				this);
		}

		public void Resume()
		{
			if (state != ETimerState.PAUSED)
			{
				return;
			}

			DateTime now = dateTimeProvider.UtcNow;

			if (!accumulate)
			{
				// Rebase so that elapsed continues from the frozen progress.
				startTimeUtc = now - savedProgress;

				estimatedFinishTimeUtc = startTimeUtc + currentDuration;

				savedProgress = TimeSpan.Zero;
			}

			lastTickUtc = now;

			state = ETimerState.STARTED;

			onResume.Publish(
				this);
		}

		public void Abort()
		{
			// Fires from EVERY state (ruling 2026-08-02).
			ZeroProgress();

			state = ETimerState.INACTIVE;

			onAbort.Publish(
				this);
		}

		public void Finish()
		{
			if (state != ETimerState.STARTED
				&& state != ETimerState.PAUSED)
			{
				return;
			}

			FinishInternal();
		}

		#endregion

		#region Callbacks

		public ISubscribableSingleArg<ITimer> OnStart => onStart;

		public ISubscribableSingleArg<ITimer> OnStartRepeated => onStartRepeated;

		public ISubscribableSingleArg<ITimer> OnPause => onPause;

		public ISubscribableSingleArg<ITimer> OnResume => onResume;

		public ISubscribableSingleArg<ITimer> OnFinish => onFinish;

		public ISubscribableSingleArg<ITimer> OnFinishRepeated => onFinishRepeated;

		public ISubscribableSingleArg<ITimer> OnAbort => onAbort;

		#endregion

		#endregion

		#region IWallClockTimer

		#region Timer state

		public DateTime StartTimeUtc => startTimeUtc;

		public DateTime EstimatedFinishTimeUtc => estimatedFinishTimeUtc;

		#endregion

		#region Countdown and Time elapsed

		public TimeSpan TimeElapsed
		{
			get
			{
				switch (state)
				{
					case ETimerState.INACTIVE:
						return TimeSpan.Zero;

					case ETimerState.STARTED:
						if (accumulate)
						{
							// Live read: accumulated total plus time since last tick.
							return savedProgress
								+ (dateTimeProvider.UtcNow - lastTickUtc);
						}

						return Min(
							dateTimeProvider.UtcNow,
							estimatedFinishTimeUtc) - startTimeUtc;

					case ETimerState.PAUSED:
						return savedProgress;

					case ETimerState.FINISHED:
					default:
						if (accumulate)
						{
							return savedProgress;
						}

						return Min(
							dateTimeProvider.UtcNow,
							estimatedFinishTimeUtc) - startTimeUtc;
				}
			}
		}

		public TimeSpan Countdown
		{
			get
			{
				if (state == ETimerState.INACTIVE)
				{
					return TimeSpan.Zero;
				}

				if (accumulate)
				{
					// Countdown toward the nominal duration; never negative.
					TimeSpan remaining = currentDuration - TimeElapsed;

					return remaining > TimeSpan.Zero
						? remaining
						: TimeSpan.Zero;
				}

				TimeSpan countdown = estimatedFinishTimeUtc
					- dateTimeProvider.UtcNow;

				return countdown > TimeSpan.Zero
					? countdown
					: TimeSpan.Zero;
			}
		}

		#endregion

		#region Duration

		public TimeSpan CurrentDuration => currentDuration;

		public TimeSpan DefaultDuration => defaultDuration;

		#endregion

		#region Controls

		public void Reset(
			TimeSpan duration)
		{
			Reset();

			currentDuration = duration;
		}

		public void Start(
			TimeSpan duration)
		{
			if (state != ETimerState.INACTIVE
				&& state != ETimerState.FINISHED)
			{
				return;
			}

			currentDuration = duration;

			Start();
		}

		#endregion

		#endregion

		#region ISynchronizable

		public void Synchronize()
		{
			if (state != ETimerState.STARTED)
			{
				return;
			}

			DateTime now = dateTimeProvider.UtcNow;

			if (accumulate)
			{
				savedProgress += now - lastTickUtc;

				lastTickUtc = now;

				return;
			}

			if (currentDuration <= TimeSpan.Zero)
			{
				// Zero/negative duration guard: finish immediately (non-repeat) or
				// exactly one repeat cycle per synchronization — the carryover loop
				// below would never terminate with a non-positive duration.
				if (!repeat)
				{
					FinishInternal();

					return;
				}

				onFinishRepeated.Publish(
					this);

				startTimeUtc = now;

				estimatedFinishTimeUtc = now;

				savedProgress = TimeSpan.Zero;

				lastTickUtc = now;

				onStartRepeated.Publish(
					this);

				return;
			}

			while (now > estimatedFinishTimeUtc)
			{
				if (!repeat)
				{
					FinishInternal();

					return;
				}

				onFinishRepeated.Publish(
					this);

				if (flushTimeElapsedOnRepeat)
				{
					startTimeUtc = now;

					estimatedFinishTimeUtc = now + currentDuration;
				}
				else
				{
					// Carryover: preserve the overshoot.
					startTimeUtc = estimatedFinishTimeUtc;

					estimatedFinishTimeUtc = estimatedFinishTimeUtc
						+ currentDuration;
				}

				savedProgress = TimeSpan.Zero;

				lastTickUtc = now;

				onStartRepeated.Publish(
					this);
			}
		}

		#endregion

		#region ISynchronizationSubscriber

		public ISubscription SynchronizationSubscription =>
			synchronizationSubscription;

		#endregion

		#region Persistence

		/// <summary>
		/// Captures the full mutable state into a serializable DTO (UTC ticks only).
		/// </summary>
		public WallClockTimerDTO CaptureState()
		{
			return new WallClockTimerDTO
			{
				ID = id,
				State = state,
				StartTimeUtcTicks = startTimeUtc.Ticks,
				EstimatedFinishTimeUtcTicks = estimatedFinishTimeUtc.Ticks,
				SavedProgressTicks = savedProgress.Ticks,
				Accumulate = accumulate,
				Repeat = repeat,
				FlushTimeElapsedOnRepeat = flushTimeElapsedOnRepeat,
				FireRepeatCallbackOnFinish = fireRepeatCallbackOnFinish,
				CurrentDurationTicks = currentDuration.Ticks,
				DefaultDurationTicks = defaultDuration.Ticks,
				LastTickUtcTicks = lastTickUtc.Ticks,
			};
		}

		/// <summary>
		/// Restores the full mutable state from a DTO. Silent — no events are published.
		/// </summary>
		public void RestoreState(
			WallClockTimerDTO dto)
		{
			id = dto.ID;

			state = dto.State;

			startTimeUtc = new DateTime(
				dto.StartTimeUtcTicks,
				DateTimeKind.Utc);

			estimatedFinishTimeUtc = new DateTime(
				dto.EstimatedFinishTimeUtcTicks,
				DateTimeKind.Utc);

			savedProgress = new TimeSpan(
				dto.SavedProgressTicks);

			accumulate = dto.Accumulate;

			repeat = dto.Repeat;

			flushTimeElapsedOnRepeat = dto.FlushTimeElapsedOnRepeat;

			fireRepeatCallbackOnFinish = dto.FireRepeatCallbackOnFinish;

			currentDuration = new TimeSpan(
				dto.CurrentDurationTicks);

			lastTickUtc = new DateTime(
				dto.LastTickUtcTicks,
				DateTimeKind.Utc);

			// DefaultDuration is readonly (constructor-provided); the DTO field is
			// informational for serialization round-trips.
		}

		#endregion

		private void FinishInternal()
		{
			// Timestamps deliberately untouched (V1 corrupted EstimatedFinishTime
			// on manual finish).
			state = ETimerState.FINISHED;

			if (repeat
				&& fireRepeatCallbackOnFinish)
			{
				onFinishRepeated.Publish(
					this);
			}

			onFinish.Publish(
				this);
		}

		private void ZeroProgress()
		{
			startTimeUtc = default;

			estimatedFinishTimeUtc = default;

			savedProgress = TimeSpan.Zero;

			lastTickUtc = default;
		}

		private static DateTime Min(
			DateTime a,
			DateTime b)
		{
			return a <= b ? a : b;
		}

		#region ICleanUppable

		public void Cleanup()
		{
			onStart.Cleanup();

			onStartRepeated.Cleanup();

			onPause.Cleanup();

			onResume.Cleanup();

			onFinish.Cleanup();

			onFinishRepeated.Cleanup();

			onAbort.Cleanup();

			if (synchronizationSubscription is ICleanuppable)
			{
				(synchronizationSubscription as ICleanuppable).Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			onStart.Dispose();

			onStartRepeated.Dispose();

			onPause.Dispose();

			onResume.Dispose();

			onFinish.Dispose();

			onFinishRepeated.Dispose();

			onAbort.Dispose();

			if (synchronizationSubscription is IDisposable)
			{
				(synchronizationSubscription as IDisposable).Dispose();
			}
		}

		#endregion
	}
}
