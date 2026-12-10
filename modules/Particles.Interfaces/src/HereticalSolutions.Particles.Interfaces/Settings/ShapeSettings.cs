using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Shape module: the volume from which particles are spawned. The chosen
	/// <see cref="Type"/> selects which of the payload fields are read.
	/// </summary>
	[Serializable]
	public struct ShapeSettings
	{
		public bool Enabled;

		public ParticleShapeType Type;

		/// <summary>Sphere/Cone radius; Circle radius; Edge half-length.</summary>
		public float Radius;

		/// <summary>Cone/Circle arc in degrees (0..360).</summary>
		public float ArcDegrees;

		/// <summary>Cone opening angle in degrees (0..90).</summary>
		public float AngleDegrees;

		/// <summary>Box half-extents.</summary>
		public Vector3 BoxHalfExtents;

		/// <summary>Fraction of the shape (from center/axis) that emits, 0..1 (hollow control).</summary>
		public float RadiusThickness;

		/// <summary>Local offset applied to all spawn positions.</summary>
		public Vector3 PositionOffset;

		/// <summary>Local euler rotation (degrees) applied to the shape.</summary>
		public Vector3 RotationOffsetDegrees;

		/// <summary>Local scale applied to the shape.</summary>
		public Vector3 Scale;

		/// <summary>Whether spawn direction aligns to the shape normal (cone/sphere) or is up.</summary>
		public bool AlignToDirection;

		public static ShapeSettings Default
		{
			get
			{
				return new ShapeSettings
				{
					Enabled = true,
					Type = ParticleShapeType.Cone,
					Radius = 0.5f,
					ArcDegrees = 360f,
					AngleDegrees = 25f,
					BoxHalfExtents = Vector3.One,
					RadiusThickness = 1f,
					PositionOffset = Vector3.Zero,
					RotationOffsetDegrees = Vector3.Zero,
					Scale = Vector3.One,
					AlignToDirection = true,
				};
			}
		}
	}
}
