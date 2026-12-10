using System;

namespace HereticalSolutions.Math.Helpers
{
	/// <summary>
	/// Domain-general numeric helpers shared across Heretical Framework modules.
	/// </summary>
	public static class MathHelpers
	{
		/// <summary>
		/// Zero-length duration threshold, in seconds. A timer whose current
		/// duration is strictly below this value is treated as having no length,
		/// so its progress is reported as zero rather than divided by it.
		/// </summary>
		public const float TimerDurationZeroThresholdSeconds = 0.0001f;

		/// <summary>
		/// Magnitude threshold for a time update, in seconds. A delta whose
		/// absolute value is strictly below this value is treated as
		/// insignificant and is skipped.
		/// </summary>
		public const float TimeUpdateMagnitudeThresholdSeconds = 0.0001f;

		/// <summary>
		/// Clamps <paramref name="val"/> into the inclusive range
		/// [<paramref name="min"/>, <paramref name="max"/>]. Returns
		/// <paramref name="min"/> when <paramref name="val"/> compares less than
		/// it, <paramref name="max"/> when it compares greater than it, and
		/// <paramref name="val"/> otherwise.
		/// </summary>
		/// <typeparam name="T">A comparable value type.</typeparam>
		/// <param name="val">The value to clamp.</param>
		/// <param name="min">The lower bound of the range.</param>
		/// <param name="max">The upper bound of the range.</param>
		/// <returns>The clamped value.</returns>
		public static T Clamp<T>(
			this T val,
			T min,
			T max)
			where T : IComparable<T>
		{
			if (val.CompareTo(min) < 0)
			{
				return min;
			}

			if (val.CompareTo(max) > 0)
			{
				return max;
			}

			return val;
		}
	}
}
