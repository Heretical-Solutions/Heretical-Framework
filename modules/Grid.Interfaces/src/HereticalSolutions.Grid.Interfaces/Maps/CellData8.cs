using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Built-in 8-byte packed cell payload (surface/nav/visibility/tilemap).
	/// Available, not mandatory — Grid maps are generic over TCell.
	/// </summary>
	[Serializable]
	[StructLayout(LayoutKind.Sequential)]
	public struct CellData8 : IEquatable<CellData8>
	{
		public byte SurfaceType;
		public byte NavigationFlags;
		public byte VisibilityFlags;
		public byte TilemapIndex;

		public bool IsWalkable => (NavigationFlags & (byte)GridNavigationFlags.Walkable) != 0;

		public bool BlocksVisibility => (VisibilityFlags & (byte)GridVisibilityFlags.Blocked) != 0;

		public bool Equals(CellData8 other)
			=> SurfaceType == other.SurfaceType
			&& NavigationFlags == other.NavigationFlags
			&& VisibilityFlags == other.VisibilityFlags
			&& TilemapIndex == other.TilemapIndex;

		public override bool Equals(object obj) => obj is CellData8 other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = SurfaceType;
				hash = (hash * 397) ^ NavigationFlags;
				hash = (hash * 397) ^ VisibilityFlags;
				hash = (hash * 397) ^ TilemapIndex;
				return hash;
			}
		}
	}

	[Flags]
	public enum GridNavigationFlags : byte
	{
		None = 0,
		Walkable = 1 << 0,
		Flyable = 1 << 1,
		Swimmable = 1 << 2,
		Climbable = 1 << 3,
	}

	[Flags]
	public enum GridVisibilityFlags : byte
	{
		None = 0,
		Visible = 1 << 0,
		Explored = 1 << 1,
		InFogOfWar = 1 << 2,
		Blocked = 1 << 3,
	}
}
