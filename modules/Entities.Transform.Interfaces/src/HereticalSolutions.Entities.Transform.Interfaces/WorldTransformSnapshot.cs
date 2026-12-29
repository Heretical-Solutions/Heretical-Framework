using System;

using System.Numerics;

namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// A resolved world-space transform plus its change version. The version
	/// starts at 1 on the first resolution and increments only when the
	/// resolved matrix actually changes on a later resolution pass, so
	/// downstream consumers (bounds, culling, replication, render snapshot
	/// write-back) can skip entities whose world transform is unchanged.
	/// </summary>
	public readonly struct WorldTransformSnapshot : IEquatable<WorldTransformSnapshot>
	{
		/// <summary>The composed world-space transform matrix.</summary>
		public readonly Matrix4x4 Matrix;

		/// <summary>Change counter; bumps only on an actual matrix change.</summary>
		public readonly uint Version;

		public WorldTransformSnapshot(Matrix4x4 matrix, uint version)
		{
			Matrix = matrix;
			Version = version;
		}

		public bool Equals(WorldTransformSnapshot other)
		{
			return Matrix == other.Matrix
				&& Version == other.Version;
		}

		public override bool Equals(object obj)
		{
			return obj is WorldTransformSnapshot other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Matrix.GetHashCode();
				hash = (hash * 397) ^ (int)Version;
				return hash;
			}
		}

		public static bool operator ==(WorldTransformSnapshot left, WorldTransformSnapshot right) => left.Equals(right);

		public static bool operator !=(WorldTransformSnapshot left, WorldTransformSnapshot right) => !left.Equals(right);

		public override string ToString()
		{
			return $"Matrix: {Matrix}, Version: {Version}";
		}
	}
}