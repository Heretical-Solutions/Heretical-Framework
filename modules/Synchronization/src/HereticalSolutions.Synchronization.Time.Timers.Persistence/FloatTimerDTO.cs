using System;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// Plain, format-agnostic snapshot of a float timer's full mutable state.
	/// It carries only the state fields, with no serializer dependency.
	/// </summary>
	[Serializable]
	public class FloatTimerDTO
	{
		public string ID;

		public ETimerState State;

		public float CurrentTimeElapsed;

		public bool Accumulate;

		public bool Repeat;

		public bool FlushTimeElapsedOnRepeat;

		public bool FireRepeatCallbackOnFinish;

		public float CurrentDuration;

		public float DefaultDuration;
	}
}
