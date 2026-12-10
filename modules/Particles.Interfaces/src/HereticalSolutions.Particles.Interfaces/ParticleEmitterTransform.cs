using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The emitter's world transform at a point in time: position, rotation, and scale.
	/// Drives spawn placement (shape samples are in emitter-local space and are transformed
	/// by this), emitter-velocity tracking (rate-over-distance, inherit-velocity), and — for
	/// local-space simulation — the localToWorld matrix applied at render time.
	/// </summary>
	public readonly struct ParticleEmitterTransform
	{
		public readonly Vector3 Position;
		public readonly Quaternion Rotation;
		public readonly Vector3 Scale;

		public ParticleEmitterTransform(Vector3 position, Quaternion rotation, Vector3 scale)
		{
			Position = position;
			Rotation = rotation;
			Scale = scale;
		}

		/// <summary>Identity transform (origin, no rotation, unit scale).</summary>
		public static readonly ParticleEmitterTransform Identity =
			new ParticleEmitterTransform(Vector3.Zero, Quaternion.Identity, Vector3.One);

		/// <summary>Position-only transform (unit scale, no rotation).</summary>
		public static ParticleEmitterTransform FromPosition(Vector3 position)
		{
			return new ParticleEmitterTransform(position, Quaternion.Identity, Vector3.One);
		}

		/// <summary>Transform an emitter-local point to world space.</summary>
		public Vector3 TransformPoint(Vector3 localPoint)
		{
			// Scale, then rotate, then translate (standard TRS).
			Vector3 scaled = localPoint * Scale;
			Vector3 rotated = Vector3.Transform(scaled, Rotation);
			return rotated + Position;
		}

		/// <summary>Transform an emitter-local direction to world space (no translation).</summary>
		public Vector3 TransformDirection(Vector3 localDirection)
		{
			Vector3 scaled = localDirection * Scale;
			return Vector3.Transform(scaled, Rotation);
		}
	}
}
