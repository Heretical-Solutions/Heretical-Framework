using System;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// The generic timer core. Implements the complete state matrix (transitions,
	/// published events, per-state query semantics) once for every value domain, as
	/// specified in plans/synchronization_v2_ARCHITECTURE.md §3.2–3.3.
	/// </summary>
	/// <remarks>
	/// Events are published with the timer itself as the <see cref="ITimer"/> argument
	/// and exposed directly as <see cref="ISubscribableSingleArg{ITimer}"/> — no casts anywhere.
	/// Subclass facades (<see cref="FloatTimer"/>, <see cref="TickTimer"/>) add the
	/// synchronization subscription appropriate for their provider's publisher type.
	/// </remarks>
	/// <typeparam name="TValue">The time value type (float seconds, uint ticks).</typeparam>
	public class ValueTimer<TValue>
		: IValueTimer<TValue>,
		  ISynchronizableWithDelta<TValue>,
		  ICleanuppable,
		  IDisposable
	{
		protected readonly ITimerValueMath<TValue> math;

		protected readonly IBroadcasterSingleArg<ITimer> onStart;

		protected readonly IBroadcasterSingleArg<ITimer> onStartRepeated;

		protected readonly IBroadcasterSingleArg<ITimer> onPause;

		protected readonly IBroadcasterSingleArg<ITimer> onResume;

		protected readonly IBroadcasterSingleArg<ITimer> onFinish;

		protected readonly IBroadcasterSingleArg<ITimer> onFinishRepeated;

		protected readonly IBroadcasterSingleArg<ITimer> onAbort;

		protected string id;

		protected ETimerState state;

		protected TValue currentTimeElapsed;

		protected TValue currentDuration;

		protected readonly TValue defaultDuration;

		protected bool accumulate;

		protected bool repeat;

		protected bool flushTimeElapsedOnRepeat;

		protected bool fireRepeatCallbackOnFinish;

		public ValueTimer(
			string id,
			ITimerValueMath<TValue> math,
			TValue defaultDuration,
			IBroadcasterSingleArg<ITimer> onStart,
			IBroadcasterSingleArg<ITimer> onStartRepeated,
			IBroadcasterSingleArg<ITimer> onPause,
			IBroadcasterSingleArg<ITimer> onResume,
			IBroadcasterSingleArg<ITimer> onFinish,
			IBroadcasterSingleArg<ITimer> onFinishRepeated,
			IBroadcasterSingleArg<ITimer> onAbort)
		{
			this.id = id;

			this.math = math;

			this.defaultDuration = defaultDuration;

			this.onStart = onStart;

			this.onStartRepeated = onStartRepeated;

			this.onPause = onPause;

			this.onResume = onResume;

			this.onFinish = onFinish;

			this.onFinishRepeated = onFinishRepeated;

			this.onAbort = onAbort;

			state = ETimerState.INACTIVE;

			currentTimeElapsed = math.Zero;

			currentDuration = defaultDuration;

			accumulate = false;

			repeat = false;

			flushTimeElapsedOnRepeat = false;

			fireRepeatCallbackOnFinish = true;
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

				return math.ProgressNormal(
					currentTimeElapsed,
					currentDuration);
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

			currentTimeElapsed = math.Zero;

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

			state = ETimerState.STARTED;

			onResume.Publish(
				this);
		}

		public void Abort()
		{
			// Fires from EVERY state (ruling 2026-08-02): subscribers — e.g. UI
			// resetting a display — must react whenever Abort is issued.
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

		#region IValueTimer

		#region Countdown and Time elapsed

		public TValue TimeElapsed =>
			state == ETimerState.INACTIVE
				? math.Zero
				: currentTimeElapsed;

		public TValue Countdown =>
			state == ETimerState.INACTIVE
				? math.Zero
				: math.Subtract(
					currentDuration,
					currentTimeElapsed);

		#endregion

		#region Duration

		public TValue CurrentDuration => currentDuration;

		public TValue DefaultDuration => defaultDuration;

		#endregion

		#region Controls

		public void Reset(
			TValue duration)
		{
			Reset();

			currentDuration = duration;
		}

		public void Start(
			TValue duration)
		{
			if (state != ETimerState.INACTIVE
				&& state != ETimerState.FINISHED)
			{
				return;
			}

			currentDuration = duration;

			Start();
		}

		public void Resume(
			TValue duration)
		{
			if (state != ETimerState.PAUSED)
			{
				return;
			}

			currentDuration = duration;

			Resume();
		}

		#endregion

		#endregion

		#region ISynchronizableWithDelta

		public void Synchronize(
			TValue delta)
		{
			Advance(
				delta);
		}

		#endregion

		/// <summary>
		/// Advances the timer by <paramref name="delta"/>. Only applies in STARTED.
		/// Handles accumulate, repeat (with or without carryover) and finish.
		/// </summary>
		protected void Advance(
			TValue delta)
		{
			if (state != ETimerState.STARTED)
			{
				return;
			}

			currentTimeElapsed = math.Add(
				currentTimeElapsed,
				delta);

			if (accumulate)
			{
				return;
			}

			if (!math.GreaterThan(
				currentDuration,
				math.Zero))
			{
				// Zero/negative duration guard: finish immediately (non-repeat) or
				// exactly one repeat cycle per advance — the carryover loop below
				// would never terminate with a non-positive duration.
				if (!repeat)
				{
					FinishInternal();

					return;
				}

				onFinishRepeated.Publish(
					this);

				currentTimeElapsed = math.Zero;

				onStartRepeated.Publish(
					this);

				return;
			}

			while (math.GreaterOrEqual(
				currentTimeElapsed,
				currentDuration))
			{
				if (!repeat)
				{
					FinishInternal();

					return;
				}

				onFinishRepeated.Publish(
					this);

				currentTimeElapsed = flushTimeElapsedOnRepeat
					? math.Zero
					: math.Subtract(
						currentTimeElapsed,
						currentDuration);

				onStartRepeated.Publish(
					this);
			}
		}

		protected void FinishInternal()
		{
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

		protected void ZeroProgress()
		{
			currentTimeElapsed = math.Zero;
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
		}

		#endregion
	}
}
