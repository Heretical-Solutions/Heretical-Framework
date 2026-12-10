using System;
using System.Numerics;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Engine-agnostic placement of a grid instance in the world:
	/// origin + full quaternion rotation + tile size. Full quaternion is required for
	/// arbitrarily-oriented interiors (ships, stations). Grid axes map to the placement's
	/// local X (grid X) and local Z (grid Y); local Y is "up" out of the grid plane.
	/// </summary>
	public struct GridPlacement : IEquatable<GridPlacement>
	{
		public Vector3 Origin;
		public Quaternion Rotation;
		public Vector2 TileSize;

		public GridPlacement(Vector3 origin, Quaternion rotation, Vector2 tileSize)
		{
			Origin = origin;
			Rotation = rotation;
			TileSize = tileSize;
		}

		public static GridPlacement Identity(Vector2 tileSize)
			=> new GridPlacement(Vector3.Zero, Quaternion.Identity, tileSize);

		/// <summary>Grid coordinates -> world position (cell center).</summary>
		public Vector3 GridToWorld(GridCoordinates coords)
		{
			Vector3 local = new Vector3(
				(coords.X + 0.5f) * TileSize.X,
				0f,
				(coords.Y + 0.5f) * TileSize.Y);

			return Origin + Vector3.Transform(local, Rotation);
		}

		/// <summary>World position -> grid coordinates (floor).</summary>
		public GridCoordinates WorldToGrid(Vector3 worldPosition)
		{
			Quaternion inverse = Quaternion.Conjugate(Quaternion.Normalize(Rotation));
			Vector3 local = Vector3.Transform(worldPosition - Origin, inverse);

			return new GridCoordinates(
				(int)Math.Floor(local.X / TileSize.X),
				(int)Math.Floor(local.Z / TileSize.Y));
		}

		/// <summary>Grid-local direction -> world direction.</summary>
		public Vector3 GridDirectionToWorld(GridCoordinates direction)
		{
			return Vector3.Transform(new Vector3(direction.X, 0f, direction.Y), Rotation);
		}

		/// <summary>World AABB of a rectangular grid (size in cells).</summary>
		public void ComputeWorldAABB(
			int widthCells, int heightCells,
			out Vector3 min, out Vector3 max)
		{
			// Corners of the grid rectangle, transformed, then encapsulated.
			Span<Vector3> corners = stackalloc Vector3[4];

			corners[0] = Origin;
			corners[1] = Origin + Vector3.Transform(
				new Vector3(widthCells * TileSize.X, 0f, 0f), Rotation);
			corners[2] = Origin + Vector3.Transform(
				new Vector3(0f, 0f, heightCells * TileSize.Y), Rotation);
			corners[3] = Origin + Vector3.Transform(
				new Vector3(widthCells * TileSize.X, 0f, heightCells * TileSize.Y), Rotation);

			min = corners[0];
			max = corners[0];

			for (int i = 1; i < 4; i++)
			{
				min = Vector3.Min(min, corners[i]);
				max = Vector3.Max(max, corners[i]);
			}
		}

		public bool Equals(GridPlacement other)
			=> Origin.Equals(other.Origin)
			&& Rotation.Equals(other.Rotation)
			&& TileSize.Equals(other.TileSize);

		public override bool Equals(object obj) => obj is GridPlacement other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Origin.GetHashCode();
				hash = (hash * 397) ^ Rotation.GetHashCode();
				hash = (hash * 397) ^ TileSize.GetHashCode();
				return hash;
			}
		}
	}
}
