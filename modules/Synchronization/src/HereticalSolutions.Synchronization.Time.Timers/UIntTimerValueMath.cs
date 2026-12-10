using HereticalSolutions.Math.Helpers;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// <see cref="ITimerValueMath{TValue}"/> for uint ticks. Stateless singleton.
	/// </summary>
	public sealed class UIntTimerValueMath
		: ITimerValueMath<uint>
	{
		public static readonly UIntTimerValueMath Instance =
			new UIntTimerValueMath();

		private UIntTimerValueMath()
		{
		}

		public uint Zero => 0u;

		public uint Add(
			uint lhs,
			uint rhs)
		{
			return lhs + rhs;
		}

		public uint Subtract(
			uint lhs,
			uint rhs)
		{
			// No underflow checks — callers own the semantics (Countdown may
			// deliberately wrap when read between the finish edge and the callback,
			// matching V1 behavior).
			return lhs - rhs;
		}

		public bool GreaterThan(
			uint lhs,
			uint rhs)
		{
			return lhs > rhs;
		}

		public bool GreaterOrEqual(
			uint lhs,
			uint rhs)
		{
			return lhs >= rhs;
		}

		public float ProgressNormal(
			uint elapsed,
			uint duration)
		{
			if (duration == 0u)
			{
				return 0f;
			}

			return ((float)elapsed / (float)duration).Clamp(
				0f,
				1f);
		}
	}
}
