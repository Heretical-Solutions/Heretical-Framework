using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Shape sampler: produces a spawn position offset and a spawn direction for the
	/// configured shape volume. Deterministic given the injected RNG. All sampling is
	/// local-space; the emitter applies the shape's position/rotation/scale offset.
	/// </summary>
	public sealed class ShapeSampler
	{
		private readonly ShapeSettings settings;

		// Precomputed rotation from euler degrees (applied to sampled offsets).
		private readonly Quaternion rotation;

		public ShapeSampler(ShapeSettings settings)
		{
			this.settings = settings;

			rotation = Quaternion.CreateFromYawPitchRoll(
				DegreesToRadians(settings.RotationOffsetDegrees.Y),
				DegreesToRadians(settings.RotationOffsetDegrees.X),
				DegreesToRadians(settings.RotationOffsetDegrees.Z));
		}

		/// <summary>
		/// Sample a spawn point. Outputs a local-space position (before emitter transform)
		/// and a normalized spawn direction (used with start speed to form velocity).
		/// </summary>
		public void Sample(ref ParticleRng rng, out Vector3 position, out Vector3 direction)
		{
			switch (settings.Type)
			{
				case ParticleShapeType.Sphere:
					SampleSphere(ref rng, false, out position, out direction);
					break;
				case ParticleShapeType.Hemisphere:
					SampleSphere(ref rng, true, out position, out direction);
					break;
				case ParticleShapeType.Cone:
					SampleCone(ref rng, out position, out direction);
					break;
				case ParticleShapeType.Box:
					SampleBox(ref rng, out position, out direction);
					break;
				case ParticleShapeType.Circle:
					SampleCircle(ref rng, out position, out direction);
					break;
				case ParticleShapeType.Edge:
					SampleEdge(ref rng, out position, out direction);
					break;
				case ParticleShapeType.Point:
				default:
					position = Vector3.Zero;
					direction = Vector3.UnitY;
					break;
			}

			// Apply local scale, rotation, and position offset.
			position = Vector3.Transform(position * settings.Scale, rotation);
			position += settings.PositionOffset;

			if (direction.LengthSquared() > 1e-8f)
				direction = Vector3.Normalize(Vector3.Transform(direction, rotation));

			if (!settings.AlignToDirection)
				direction = Vector3.UnitY;
		}

		private void SampleSphere(ref ParticleRng rng, bool hemisphere, out Vector3 position, out Vector3 direction)
		{
			// Uniform direction on the sphere.
			float z = rng.NextFloat(-1f, 1f);
			float theta = rng.NextFloat(0f, MathF.PI * 2f);
			float r = Sqrt(1f - z * z);
			var dir = new Vector3(r * Cos(theta), r * Sin(theta), z);

			if (hemisphere)
			{
				dir.Y = MathF.Abs(dir.Y);
			}

			// Radius with hollow control (RadiusThickness: 1 = full volume, 0 = shell).
			float minRadius = settings.Radius * (1f - settings.RadiusThickness);
			float radius = rng.NextFloat(minRadius, settings.Radius);

			position = dir * radius;
			direction = dir;
		}

		private void SampleCone(ref ParticleRng rng, out Vector3 position, out Vector3 direction)
		{
			// Spawn on a disc of the given arc, emit within the cone opening angle.
			float angle = rng.NextFloat(0f, DegreesToRadians(settings.ArcDegrees));
			float minRadius = settings.Radius * (1f - settings.RadiusThickness);
			float radius = rng.NextFloat(minRadius, settings.Radius);

			position = new Vector3(Cos(angle) * radius, 0f, Sin(angle) * radius);

			// Direction within cone: lerp between up (+Y) and the rim direction.
			float coneAngle = DegreesToRadians(settings.AngleDegrees);
			float t = rng.NextFloat(0f, 1f) * coneAngle;
			var radialDir = Vector3.Normalize(new Vector3(Cos(angle), 0f, Sin(angle)));
			direction = Vector3.Normalize(
				Vector3.UnitY * Cos(t) + radialDir * Sin(t));
		}

		private void SampleBox(ref ParticleRng rng, out Vector3 position, out Vector3 direction)
		{
			position = new Vector3(
				rng.NextFloat(-settings.BoxHalfExtents.X, settings.BoxHalfExtents.X),
				rng.NextFloat(-settings.BoxHalfExtents.Y, settings.BoxHalfExtents.Y),
				rng.NextFloat(-settings.BoxHalfExtents.Z, settings.BoxHalfExtents.Z));
			direction = Vector3.UnitY;
		}

		private void SampleCircle(ref ParticleRng rng, out Vector3 position, out Vector3 direction)
		{
			float angle = rng.NextFloat(0f, DegreesToRadians(settings.ArcDegrees));
			float minRadius = settings.Radius * (1f - settings.RadiusThickness);
			float radius = rng.NextFloat(minRadius, settings.Radius);

			position = new Vector3(Cos(angle) * radius, 0f, Sin(angle) * radius);
			direction = Vector3.UnitY;
		}

		private void SampleEdge(ref ParticleRng rng, out Vector3 position, out Vector3 direction)
		{
			float x = rng.NextFloat(-settings.Radius, settings.Radius);
			position = new Vector3(x, 0f, 0f);
			direction = Vector3.UnitY;
		}

		private static float DegreesToRadians(float degrees)
		{
			return degrees * (MathF.PI / 180f);
		}

		private static float Sqrt(float v)
		{
			return (float)Math.Sqrt(v);
		}

		private static float Cos(float v)
		{
			return (float)Math.Cos(v);
		}

		private static float Sin(float v)
		{
			return (float)Math.Sin(v);
		}
	}
}
