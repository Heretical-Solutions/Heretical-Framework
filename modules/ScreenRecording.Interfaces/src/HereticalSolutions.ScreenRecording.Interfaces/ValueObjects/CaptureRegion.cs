using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A rectangular capture region, with an <b>explicit</b> full-screen rule.
	///
	/// There is exactly one way to mean "full screen": <see cref="IsFullScreen"/> is true.
	/// There is no magic <c>(0,0,0,0)</c> sentinel and no null convention. When
	/// <see cref="IsFullScreen"/> is true the X/Y/Width/Height values are ignored
	/// (the source resolves the actual pixel bounds at capture time).
	/// </summary>
	public readonly struct CaptureRegion
		: IEquatable<CaptureRegion>
	{
		/// <summary>Left offset in pixels (ignored when <see cref="IsFullScreen"/>).</summary>
		public int X { get; }

		/// <summary>Top offset in pixels (ignored when <see cref="IsFullScreen"/>).</summary>
		public int Y { get; }

		/// <summary>Width in pixels (ignored when <see cref="IsFullScreen"/>).</summary>
		public int Width { get; }

		/// <summary>Height in pixels (ignored when <see cref="IsFullScreen"/>).</summary>
		public int Height { get; }

		/// <summary>True = capture the entire source; X/Y/Width/Height are ignored.</summary>
		public bool IsFullScreen { get; }

		private CaptureRegion(int x, int y, int width, int height, bool isFullScreen)
		{
			X = x;
			Y = y;
			Width = width;
			Height = height;
			IsFullScreen = isFullScreen;
		}

		/// <summary>The full-screen region (the only "full screen" value).</summary>
		public static CaptureRegion FullScreen => new CaptureRegion(0, 0, 0, 0, true);

		/// <summary>Creates an explicit rectangular region.</summary>
		public static CaptureRegion FromBounds(int x, int y, int width, int height)
		{
			if (width <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(width), "Region width must be positive.");
			}

			if (height <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(height), "Region height must be positive.");
			}

			return new CaptureRegion(x, y, width, height, false);
		}

		/// <inheritdoc/>
		public bool Equals(CaptureRegion other)
		{
			if (IsFullScreen != other.IsFullScreen)
			{
				return false;
			}

			// Two full-screen regions are equal regardless of the (ignored) bounds.
			if (IsFullScreen)
			{
				return true;
			}

			return X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is CaptureRegion other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			return IsFullScreen
				? HashCode.Combine(true)
				: HashCode.Combine(false, X, Y, Width, Height);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return IsFullScreen
				? "FullScreen"
				: $"({X},{Y}) {Width}x{Height}";
		}

		public static bool operator ==(CaptureRegion left, CaptureRegion right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(CaptureRegion left, CaptureRegion right)
		{
			return !left.Equals(right);
		}
	}
}
