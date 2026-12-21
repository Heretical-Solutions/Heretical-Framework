using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A video resolution (immutable).
	/// </summary>
	public readonly struct Resolution
		: IEquatable<Resolution>
	{
		public int Width { get; }

		public int Height { get; }

		public Resolution(int width, int height)
		{
			if (width <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(width));
			}

			if (height <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(height));
			}

			Width = width;
			Height = height;
		}

		public static Resolution HD720 => new Resolution(1280, 720);

		public static Resolution HD1080 => new Resolution(1920, 1080);

		public static Resolution QHD => new Resolution(2560, 1440);

		public static Resolution UHD4K => new Resolution(3840, 2160);

		/// <inheritdoc/>
		public bool Equals(Resolution other)
		{
			return Width == other.Width && Height == other.Height;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is Resolution other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			return HashCode.Combine(Width, Height);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"{Width}x{Height}";
		}

		public static bool operator ==(Resolution left, Resolution right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(Resolution left, Resolution right)
		{
			return !left.Equals(right);
		}
	}
}
