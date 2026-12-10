using System;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Chunk coordinates within a chunked map.
	/// </summary>
	[Serializable]
	public struct ChunkCoordinates : IEquatable<ChunkCoordinates>
	{
		public int X;
		public int Y;

		public ChunkCoordinates(int x, int y)
		{
			X = x;
			Y = y;
		}

		/// <summary>Sign-safe packing into long for dictionary keys (negatives-safe).</summary>
		public long Pack()
		{
			return ((long)(uint)X << 32) | (uint)Y;
		}

		public static ChunkCoordinates Unpack(long packed)
		{
			return new ChunkCoordinates((int)(packed >> 32), (int)(packed & 0xFFFFFFFF));
		}

		public bool Equals(ChunkCoordinates other) => X == other.X && Y == other.Y;

		public override bool Equals(object obj) => obj is ChunkCoordinates other && Equals(other);

		public override int GetHashCode()
		{
			unchecked { return (X * 397) ^ Y; }
		}

		public override string ToString() => $"Chunk({X}, {Y})";

		public static bool operator ==(ChunkCoordinates a, ChunkCoordinates b) => a.Equals(b);
		public static bool operator !=(ChunkCoordinates a, ChunkCoordinates b) => !a.Equals(b);
	}
}
