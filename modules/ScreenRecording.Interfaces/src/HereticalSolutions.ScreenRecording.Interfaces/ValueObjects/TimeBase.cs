using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A rational time base for presentation timestamps: the fraction of a second
	/// that one tick represents (<see cref="Numerator"/>/<see cref="Denominator"/>).
	/// Timestamps (<see cref="IVideoFrame.PtsTicks"/>, <see cref="IAudioBuffer.PtsTicks"/>)
	/// are expressed as integer ticks in a given <see cref="TimeBase"/>.
	/// </summary>
	public readonly struct TimeBase
		: IEquatable<TimeBase>
	{
		/// <summary>Numerator of the seconds-per-tick fraction.</summary>
		public int Numerator { get; }

		/// <summary>Denominator of the seconds-per-tick fraction (ticks per second).</summary>
		public int Denominator { get; }

		public TimeBase(int numerator, int denominator)
		{
			if (denominator <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(denominator), "Denominator must be positive.");
			}

			Numerator = numerator;
			Denominator = denominator;
		}

		/// <summary>
		/// The canonical time base used by the shared recording clock: 1/10,000,000 s
		/// per tick (same resolution as <see cref="TimeSpan.Ticks"/>), so conversions
		/// to <see cref="TimeSpan"/> are lossless.
		/// </summary>
		public static TimeBase Default => new TimeBase(1, 10_000_000);

		/// <summary>Ticks per second in this time base.</summary>
		public double TicksPerSecond => (double)Denominator / Numerator;

		/// <summary>Converts ticks in this time base to a <see cref="TimeSpan"/>.</summary>
		public TimeSpan ToTimeSpan(long ticks)
		{
			// Scale to .NET's 100ns ticks.
			double dotNetTicks = ticks * (Numerator / (double)Denominator) * TimeSpan.TicksPerSecond;
			return TimeSpan.FromTicks((long)dotNetTicks);
		}

		/// <summary>Converts a <see cref="TimeSpan"/> to ticks in this time base.</summary>
		public long FromTimeSpan(TimeSpan value)
		{
			double ticks = value.Ticks * (Denominator / (double)(Numerator * TimeSpan.TicksPerSecond));
			return (long)ticks;
		}

		/// <inheritdoc/>
		public bool Equals(TimeBase other)
		{
			// Compare normalized ratio.
			return (long)Numerator * other.Denominator == (long)other.Numerator * Denominator;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is TimeBase other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			return HashCode.Combine(Numerator, Denominator);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"{Numerator}/{Denominator}";
		}

		public static bool operator ==(TimeBase left, TimeBase right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(TimeBase left, TimeBase right)
		{
			return !left.Equals(right);
		}
	}
}
