using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A display/monitor reported by <see cref="IRecordingCapabilities.AvailableDisplays"/>.
	/// </summary>
	public readonly struct Display
		: IEquatable<Display>
	{
		public int Index { get; }

		public string Name { get; }

		public Resolution Resolution { get; }

		public bool IsPrimary { get; }

		public Display(int index, string name, Resolution resolution, bool isPrimary)
		{
			Index = index;
			Name = name;
			Resolution = resolution;
			IsPrimary = isPrimary;
		}

		/// <inheritdoc/>
		public bool Equals(Display other)
		{
			return Index == other.Index;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is Display other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			return Index;
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return IsPrimary
				? $"{Name} ({Resolution}) - Primary"
				: $"{Name} ({Resolution})";
		}

		public static bool operator ==(Display left, Display right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(Display left, Display right)
		{
			return !left.Equals(right);
		}
	}
}
