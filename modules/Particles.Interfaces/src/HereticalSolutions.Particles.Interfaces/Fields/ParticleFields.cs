namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The set of well-known per-particle field descriptors. Modules reference these
	/// constants when declaring <c>RequiredFields</c>; the pool lays out one column per
	/// active field. Custom fields may be defined by user modules via
	/// <see cref="ParticleField"/> directly.
	/// </summary>
	public static class ParticleFields
	{
		/// <summary>World/local position (Vector3).</summary>
		public static readonly ParticleField Position = new ParticleField("Position", ParticleFieldType.Vector3);

		/// <summary>Velocity (Vector3).</summary>
		public static readonly ParticleField Velocity = new ParticleField("Velocity", ParticleFieldType.Vector3);

		/// <summary>RGBA color (Vector4).</summary>
		public static readonly ParticleField Color = new ParticleField("Color", ParticleFieldType.Vector4);

		/// <summary>Uniform size / scale (scalar).</summary>
		public static readonly ParticleField Size = new ParticleField("Size", ParticleFieldType.Scalar);

		/// <summary>Rotation around the facing axis, radians (scalar).</summary>
		public static readonly ParticleField Rotation = new ParticleField("Rotation", ParticleFieldType.Scalar);

		/// <summary>Age in seconds since spawn (scalar).</summary>
		public static readonly ParticleField Age = new ParticleField("Age", ParticleFieldType.Scalar);

		/// <summary>Total lifetime in seconds assigned at spawn (scalar).</summary>
		public static readonly ParticleField Lifetime = new ParticleField("Lifetime", ParticleFieldType.Scalar);

		/// <summary>Remaining life in seconds (scalar). Drives kill.</summary>
		public static readonly ParticleField RemainingLife = new ParticleField("RemainingLife", ParticleFieldType.Scalar);

		/// <summary>Per-particle random seed (scalar, 0..1) for deterministic variation.</summary>
		public static readonly ParticleField RandomSeed = new ParticleField("RandomSeed", ParticleFieldType.Scalar);

		/// <summary>Start-of-life color (Vector4), kept so over-lifetime modules can lerp from it.</summary>
		public static readonly ParticleField StartColor = new ParticleField("StartColor", ParticleFieldType.Vector4);

		/// <summary>Start-of-life size (scalar), for over-lifetime scaling relative to spawn.</summary>
		public static readonly ParticleField StartSize = new ParticleField("StartSize", ParticleFieldType.Scalar);

		/// <summary>Start-of-life rotation (scalar), for over-lifetime rotation relative to spawn.</summary>
		public static readonly ParticleField StartRotation = new ParticleField("StartRotation", ParticleFieldType.Scalar);

		/// <summary>Base (un-noised) velocity, retained when the Noise module perturbs velocity.</summary>
		public static readonly ParticleField BaseVelocity = new ParticleField("BaseVelocity", ParticleFieldType.Vector3);

		/// <summary>Angular velocity around the facing axis, radians/sec (scalar).</summary>
		public static readonly ParticleField AngularVelocity = new ParticleField("AngularVelocity", ParticleFieldType.Scalar);

		/// <summary>3D orientation as a quaternion (Vector4: x,y,z,w). Used by mesh render mode
		/// and 3D-rotation modules; the scalar Rotation field stays the cheap 2D billboard case.</summary>
		public static readonly ParticleField Rotation3D = new ParticleField("Rotation3D", ParticleFieldType.Vector4);
	}
}
