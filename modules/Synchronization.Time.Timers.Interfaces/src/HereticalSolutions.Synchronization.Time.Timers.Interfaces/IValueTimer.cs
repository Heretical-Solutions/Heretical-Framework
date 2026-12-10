namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer whose progress is measured in values of <typeparamref name="TValue"/>
	/// (for example, float seconds or uint ticks).
	/// </summary>
	/// <typeparam name="TValue">The time value type.</typeparam>
	public interface IValueTimer<TValue>
		: ITimer
	{
		#region Countdown and Time elapsed

		TValue TimeElapsed { get; }

		/// <summary>
		/// Duration minus elapsed. Unclamped: may be negative (float) or underflow
		/// (uint) when read between the finish edge and the finish callback.
		/// </summary>
		TValue Countdown { get; }

		#endregion

		#region Duration

		TValue CurrentDuration { get; }

		TValue DefaultDuration { get; }

		#endregion

		#region Controls

		/// <summary>
		/// Resets the timer and sets the current duration.
		/// </summary>
		void Reset(
			TValue duration);

		/// <summary>
		/// Starts the timer with the given duration. Fully ignored (including the
		/// duration change) when the timer is STARTED or PAUSED.
		/// </summary>
		void Start(
			TValue duration);

		/// <summary>
		/// Resumes the timer with the given duration. Only applies from PAUSED.
		/// </summary>
		void Resume(
			TValue duration);

		#endregion
	}
}
