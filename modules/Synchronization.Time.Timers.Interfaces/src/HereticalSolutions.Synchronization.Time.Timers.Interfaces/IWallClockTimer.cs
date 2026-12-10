using System;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// A timer backed by wall-clock time (via <see cref="IDateTimeProvider"/>),
	/// persisting across sessions and keeping "ticking" while the application is
	/// closed. All timestamps are UTC.
	/// </summary>
	public interface IWallClockTimer
		: ITimer,
		  ISynchronizable,
		  ISynchronizationSubscriber
	{
		#region Timer state

		DateTime StartTimeUtc { get; }

		/// <summary>
		/// The estimated wall-clock moment of completion. Never modified by Finish().
		/// </summary>
		DateTime EstimatedFinishTimeUtc { get; }

		#endregion

		#region Countdown and Time elapsed

		TimeSpan TimeElapsed { get; }

		TimeSpan Countdown { get; }

		#endregion

		#region Duration

		TimeSpan CurrentDuration { get; }

		TimeSpan DefaultDuration { get; }

		#endregion

		#region Controls

		void Reset(
			TimeSpan duration);

		void Start(
			TimeSpan duration);

		#endregion
	}
}
