using HereticalSolutions.Math.Helpers;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// <see cref="ITimerValueMath{TValue}"/> for float seconds. Stateless singleton.
	/// </summary>
	public sealed class FloatTimerValueMath
		: ITimerValueMath<float>
	{
		public static readonly FloatTimerValueMath Instance =
			new FloatTimerValueMath();

		private FloatTimerValueMath()
		{
		}

		public float Zero => 0f;

		public float Add(
			float lhs,
			float rhs)
		{
			return lhs + rhs;
		}

		public float Subtract(
			float lhs,
			float rhs)
		{
			return lhs - rhs;
		}

		public bool GreaterThan(
			float lhs,
			float rhs)
		{
			return lhs > rhs;
		}

		public bool GreaterOrEqual(
			float lhs,
			float rhs)
		{
			return lhs >= rhs;
		}

		public float ProgressNormal(
			float elapsed,
			float duration)
		{
			if (duration < MathHelpers.TimerDurationZeroThresholdSeconds)
			{
				return 0f;
			}

			return (elapsed / duration).Clamp(
				0f,
				1f);
		}
	}
}
