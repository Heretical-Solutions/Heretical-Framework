using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The complete "settings in" contract: a serializable description of a particle
	/// system. The main module is always active; every other module is toggled by its
	/// own <c>Enabled</c> flag. Disabled modules contribute neither memory (via the
	/// dynamic field schema) nor CPU.
	///
	/// Pure data, engine-free, no runtime state — the same DTO can be authored in a
	/// UI, serialized to disk, and handed to <see cref="IParticleSystemFactory.Create"/>
	/// to produce a live <see cref="IParticleSystemInstance"/>.
	/// </summary>
	[Serializable]
	public sealed class ParticleSystemSettings
	{
		/// <summary>Always-on main module (duration, looping, spawn props, gravity, capacity, seed).</summary>
		public MainSettings Main = MainSettings.Default;

		/// <summary>Emission (rate + bursts).</summary>
		public EmissionSettings Emission = EmissionSettings.Default;

		/// <summary>Spawn shape volume.</summary>
		public ShapeSettings Shape = ShapeSettings.Default;

		/// <summary>Color over lifetime.</summary>
		public ColorOverLifetimeSettings ColorOverLifetime = ColorOverLifetimeSettings.Default;

		/// <summary>Size over lifetime.</summary>
		public SizeOverLifetimeSettings SizeOverLifetime = SizeOverLifetimeSettings.Default;

		/// <summary>Rotation over lifetime.</summary>
		public RotationOverLifetimeSettings RotationOverLifetime = RotationOverLifetimeSettings.Default;

		/// <summary>Velocity over lifetime.</summary>
		public VelocityOverLifetimeSettings VelocityOverLifetime = VelocityOverLifetimeSettings.Default;

		/// <summary>Force over lifetime.</summary>
		public ForceOverLifetimeSettings ForceOverLifetime = ForceOverLifetimeSettings.Default;

		/// <summary>Limit velocity / dampen over lifetime.</summary>
		public LimitVelocitySettings LimitVelocity = LimitVelocitySettings.Default;

		/// <summary>Noise / turbulence.</summary>
		public NoiseSettings Noise = NoiseSettings.Default;

		/// <summary>Inherit emitter velocity.</summary>
		public InheritVelocitySettings InheritVelocity = InheritVelocitySettings.Default;

		/// <summary>Color by speed.</summary>
		public ColorBySpeedSettings ColorBySpeed = ColorBySpeedSettings.Default;

		/// <summary>Size by speed.</summary>
		public SizeBySpeedSettings SizeBySpeed = SizeBySpeedSettings.Default;

		/// <summary>Rotation by speed.</summary>
		public RotationBySpeedSettings RotationBySpeed = RotationBySpeedSettings.Default;

		/// <summary>Texture sheet animation (flipbook), applied in the render path.</summary>
		public TextureSheetAnimationSettings TextureSheetAnimation = TextureSheetAnimationSettings.Default;

		/// <summary>External force fields (wind / attraction point).</summary>
		public ExternalForcesSettings ExternalForces = ExternalForcesSettings.Default;

		/// <summary>Collision (planes).</summary>
		public CollisionSettings Collision = CollisionSettings.Default;

		/// <summary>Sub-emitters (child effects fired on particle triggers).</summary>
		public SubEmittersSettings SubEmitters = SubEmittersSettings.Default;

		/// <summary>Lights (emit real lights from a capped subset of particles).</summary>
		public LightsSettings Lights = LightsSettings.Default;

		/// <summary>Renderer (how particles become geometry / render commands).</summary>
		public RendererSettings Renderer = RendererSettings.Default;

		/// <summary>
		/// Structural validation. Returns false and a human-readable reason when the
		/// settings are inconsistent (e.g. negative capacity, zero fixed-step rate).
		/// </summary>
		public bool Validate(out string reason)
		{
			if (Main.MaxParticles <= 0)
			{
				reason = "Main.MaxParticles must be > 0.";
				return false;
			}

			if (Main.FixedStepHz <= 0)
			{
				reason = "Main.FixedStepHz must be > 0.";
				return false;
			}

			if (Main.Duration <= 0f)
			{
				reason = "Main.Duration must be > 0.";
				return false;
			}

			if (Main.EmitterScale <= 0f)
			{
				reason = "Main.EmitterScale must be > 0.";
				return false;
			}

			reason = null;
			return true;
		}
	}
}
