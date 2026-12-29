using System;

using System.Numerics;

namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// Local (parent-space) transform: position, rotation, and scale.
	/// <see cref="ToMatrix"/> composes the TRS matrix in the framework's
	/// row-vector convention (scale, then rotate, then translate), matching the
	/// render math's TRS composition so consumers can move between the two
	/// without a behavior change.
	/// </summary>
	public readonly struct LocalTransform : IEquatable<LocalTransform>
	{
		/// <summary>Translation in the parent's space.</summary>
		public readonly Vector3 Position;

		/// <summary>Rotation in the parent's space.</summary>
		public readonly Quaternion Rotation;

		/// <summary>Per-axis scale in the parent's space.</summary>
		public readonly Vector3 Scale;

		public LocalTransform(
			Vector3 position,
			Quaternion rotation,
			Vector3 scale)
		{
			Position = position;
			Rotation = rotation;
			Scale = scale;
		}

		/// <summary>
		/// The TRS matrix (row-vector convention: scale, then rotate, then
		/// translate), identical in composition to the render math's TRS.
		/// </summary>
		public Matrix4x4 ToMatrix()
		{
			return Matrix4x4.CreateScale(Scale)
				* Matrix4x4.CreateFromQuaternion(Rotation)
				* Matrix4x4.CreateTranslation(Position);
		}

		public bool Equals(LocalTransform other)
		{
			return Position == other.Position
				&& Rotation == other.Rotation
				&& Scale == other.Scale;
		}

		public override bool Equals(object obj)
		{
			return obj is LocalTransform other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Position.GetHashCode();
				hash = (hash * 397) ^ Rotation.GetHashCode();
				hash = (hash * 397) ^ Scale.GetHashCode();
				return hash;
			}
		}

		public static bool operator ==(LocalTransform left, LocalTransform right) => left.Equals(right);

		public static bool operator !=(LocalTransform left, LocalTransform right) => !left.Equals(right);

		public override string ToString()
		{
			return $"Position: {Position}, Rotation: {Rotation}, Scale: {Scale}";
		}
	}
}