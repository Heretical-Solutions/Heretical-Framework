using System;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// Plain, format-agnostic snapshot of a wall-clock timer's full mutable state
	/// (UTC ticks only — no DateTime/TimeSpan fields). It carries only the state
	/// fields, with no serializer dependency.
	/// </summary>
	[Serializable]
	public class WallClockTimerDTO
	{
		public string ID;

		public ETimerState State;

		public long StartTimeUtcTicks;

		public long EstimatedFinishTimeUtcTicks;

		public long SavedProgressTicks;

		public bool Accumulate;

		public bool Repeat;

		public bool FlushTimeElapsedOnRepeat;

		public bool FireRepeatCallbackOnFinish;

		public long CurrentDurationTicks;

		public long DefaultDurationTicks;

		public long LastTickUtcTicks;
	}
}
