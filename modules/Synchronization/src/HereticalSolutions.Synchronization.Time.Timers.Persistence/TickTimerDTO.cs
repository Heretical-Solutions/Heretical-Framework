using System;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// Plain, format-agnostic snapshot of a tick timer's full mutable state.
	/// It carries only the state fields, with no serializer dependency.
	/// </summary>
	[Serializable]
	public class TickTimerDTO
	{
		public string ID;

		public ETimerState State;

		public uint CurrentTimeElapsed;

		public bool Accumulate;

		public bool Repeat;

		public bool FlushTimeElapsedOnRepeat;

		public bool FireRepeatCallbackOnFinish;

		public uint CurrentDuration;

		public uint DefaultDuration;
	}
}
