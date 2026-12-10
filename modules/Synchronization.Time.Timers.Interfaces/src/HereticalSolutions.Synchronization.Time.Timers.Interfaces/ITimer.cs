using HereticalSolutions.Delegates;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A countdown / accumulator timer with a four-state lifecycle
	/// (<see cref="ETimerState.INACTIVE"/> → <see cref="ETimerState.STARTED"/> ⇄
	/// <see cref="ETimerState.PAUSED"/> → <see cref="ETimerState.FINISHED"/>).
	/// </summary>
	/// <remarks>
	/// The full state matrix (transitions, published events, per-state query
	/// semantics) is specified in plans/synchronization_v2_ARCHITECTURE.md §3.2.
	/// Events are exposed directly as <see cref="ISubscribableSingleArg{ITimer}"/>; the
	/// published value is the timer itself (as <see cref="ITimer"/>).
	/// </remarks>
	public interface ITimer
	{
		string ID { get; }

		ETimerState State { get; }

		/// <summary>
		/// Normalized progress in [0..1]. Specified semantics: 0 in Accumulate mode —
		/// there is no normalized progress toward completion when the timer accumulates.
		/// </summary>
		float ProgressNormal { get; }

		#region Controls

		/// <summary>
		/// When true, the timer counts up indefinitely and never finishes by itself.
		/// </summary>
		bool Accumulate { get; set; }

		/// <summary>
		/// When true, the timer restarts automatically upon reaching its duration.
		/// </summary>
		bool Repeat { get; set; }

		/// <summary>
		/// When true, repeating discards carryover elapsed time instead of preserving it.
		/// </summary>
		bool FlushTimeElapsedOnRepeat { get; set; }

		/// <summary>
		/// When true (and <see cref="Repeat"/> is set), a manual <see cref="Finish"/>
		/// also publishes <see cref="OnFinishRepeated"/> before <see cref="OnFinish"/>.
		/// </summary>
		bool FireRepeatCallbackOnFinish { get; set; }

		void Reset();

		void Start();

		void Pause();

		void Resume();

		/// <summary>
		/// Terminates the timer, zeroes progress and publishes <see cref="OnAbort"/>
		/// from every state.
		/// </summary>
		void Abort();

		void Finish();

		#endregion

		#region Callbacks

		ISubscribableSingleArg<ITimer> OnStart { get; }

		ISubscribableSingleArg<ITimer> OnStartRepeated { get; }

		ISubscribableSingleArg<ITimer> OnPause { get; }

		ISubscribableSingleArg<ITimer> OnResume { get; }

		ISubscribableSingleArg<ITimer> OnFinish { get; }

		ISubscribableSingleArg<ITimer> OnFinishRepeated { get; }

		/// <summary>
		/// Published whenever <see cref="Abort"/> is issued, from every state.
		/// </summary>
		ISubscribableSingleArg<ITimer> OnAbort { get; }

		#endregion
	}
}
