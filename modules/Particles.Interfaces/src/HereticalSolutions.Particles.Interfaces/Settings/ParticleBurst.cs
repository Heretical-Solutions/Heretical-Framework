using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A single burst: at <see cref="Time"/> seconds into the emission cycle, emit
	/// between <see cref="CountMin"/> and <see cref="CountMax"/> particles.
	/// </summary>
	[Serializable]
	public struct ParticleBurst
	{
		public float Time;
		public int CountMin;
		public int CountMax;
		public int CycleCount;
		public float RepeatInterval;

		public ParticleBurst(float time, int count)
			: this(time, count, count, 1, 0f)
		{
		}

		public ParticleBurst(float time, int countMin, int countMax, int cycleCount, float repeatInterval)
		{
			Time = time;
			CountMin = countMin;
			CountMax = countMax;
			CycleCount = cycleCount;
			RepeatInterval = repeatInterval;
		}
	}
}
