using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// 2D integer grid coordinates. Row-major indexing via ToIndex is the canonical
	/// 1-D form; no hashing of negatives anywhere.
	/// </summary>
	[Serializable]
	[StructLayout(LayoutKind.Sequential)]
	public struct GridCoordinates : IEquatable<GridCoordinates>
	{
		public int X;
		public int Y;

		public GridCoordinates(int x, int y)
		{
			X = x;
			Y = y;
		}

		public int ToIndex(int gridWidth) => Y * gridWidth + X;

		public static GridCoordinates FromIndex(int index, int gridWidth)
		{
			return new GridCoordinates(index % gridWidth, index / gridWidth);
		}

		/// <summary>Sign-safe packing into long for dictionary keys (negatives-safe).</summary>
		public long Pack()
		{
			return ((long)(uint)X << 32) | (uint)Y;
		}

		public static GridCoordinates Unpack(long packed)
		{
			return new GridCoordinates((int)(packed >> 32), (int)(packed & 0xFFFFFFFF));
		}

		public bool Equals(GridCoordinates other) => X == other.X && Y == other.Y;

		public override bool Equals(object obj) => obj is GridCoordinates other && Equals(other);

		public override int GetHashCode()
		{
			unchecked { return (X * 397) ^ Y; }
		}

		public override string ToString() => $"({X}, {Y})";

		public static bool operator ==(GridCoordinates a, GridCoordinates b) => a.Equals(b);
		public static bool operator !=(GridCoordinates a, GridCoordinates b) => !a.Equals(b);

		public static GridCoordinates operator +(GridCoordinates a, GridCoordinates b)
			=> new GridCoordinates(a.X + b.X, a.Y + b.Y);

		public static GridCoordinates operator -(GridCoordinates a, GridCoordinates b)
			=> new GridCoordinates(a.X - b.X, a.Y - b.Y);

		public static readonly GridCoordinates Zero = new GridCoordinates(0, 0);
		public static readonly GridCoordinates Up = new GridCoordinates(0, 1);
		public static readonly GridCoordinates Down = new GridCoordinates(0, -1);
		public static readonly GridCoordinates Left = new GridCoordinates(-1, 0);
		public static readonly GridCoordinates Right = new GridCoordinates(1, 0);
	}
}
