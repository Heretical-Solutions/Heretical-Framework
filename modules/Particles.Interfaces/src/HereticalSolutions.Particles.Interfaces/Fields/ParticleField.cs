using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Element type of a single per-particle field in the dynamic schema.
	/// Determines the field's size and alignment in the pool layout.
	/// </summary>
	public enum ParticleFieldType
	{
		/// <summary>4 bytes (float, int, uint, bool-as-int).</summary>
		Scalar,

		/// <summary>8 bytes (Vector2).</summary>
		Vector2,

		/// <summary>12 bytes (Vector3).</summary>
		Vector3,

		/// <summary>16 bytes (Vector4 / RGBA color).</summary>
		Vector4,
	}

	/// <summary>
	/// A typed descriptor for one per-particle field. Modules declare the fields
	/// they need; the pool computes a runtime layout (offset/stride) from the set
	/// of required fields. Identity is by <see cref="Id"/> (a stable string).
	/// </summary>
	public readonly struct ParticleField : IEquatable<ParticleField>
	{
		/// <summary>Stable identifier, e.g. "Position", "Velocity", "Color", "RemainingLife".</summary>
		public readonly string Id;

		/// <summary>Element type / size class of the field.</summary>
		public readonly ParticleFieldType Type;

		public ParticleField(string id, ParticleFieldType type)
		{
			Id = id;
			Type = type;
		}

		/// <summary>Size in bytes of one element of this field.</summary>
		public int SizeInBytes
		{
			get
			{
				switch (Type)
				{
					case ParticleFieldType.Scalar: return 4;
					case ParticleFieldType.Vector2: return 8;
					case ParticleFieldType.Vector3: return 12;
					case ParticleFieldType.Vector4: return 16;
					default: throw new ArgumentOutOfRangeException();
				}
			}
		}

		public bool Equals(ParticleField other)
		{
			return Id == other.Id && Type == other.Type;
		}

		public override bool Equals(object obj)
		{
			return obj is ParticleField other && Equals(other);
		}

		public override int GetHashCode()
		{
			return (Id != null ? Id.GetHashCode() : 0) * 397 ^ (int)Type;
		}
	}
}
