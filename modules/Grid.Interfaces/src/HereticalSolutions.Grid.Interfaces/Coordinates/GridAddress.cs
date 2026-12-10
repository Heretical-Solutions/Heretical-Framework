using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Universal address of a cell: grid instance + coordinates. Every cross-grid query
	/// returns GridAddress — a bare coordinate is meaningless without its grid.
	/// </summary>
	[Serializable]
	[StructLayout(LayoutKind.Sequential)]
	public struct GridAddress : IEquatable<GridAddress>
	{
		public int GridId;
		public GridCoordinates Coords;

		public GridAddress(int gridId, GridCoordinates coords)
		{
			GridId = gridId;
			Coords = coords;
		}

		public bool Equals(GridAddress other)
			=> GridId == other.GridId && Coords.Equals(other.Coords);

		public override bool Equals(object obj) => obj is GridAddress other && Equals(other);

		public override int GetHashCode()
		{
			unchecked { return (GridId * 397) ^ Coords.GetHashCode(); }
		}

		public override string ToString() => $"Grid{GridId}:{Coords}";

		public static bool operator ==(GridAddress a, GridAddress b) => a.Equals(b);
		public static bool operator !=(GridAddress a, GridAddress b) => !a.Equals(b);
	}
}
