namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Detects whether applying a new settings DTO onto a live instance requires a
	/// structural rebuild (new pool layout / new module set) or can be hot-applied in place.
	///
	/// Structural changes (require rebuild): module <c>Enabled</c> toggles, MaxParticles,
	/// SimulationSpace, FixedStepHz, RandomSeed. Everything else is hot-safe.
	/// </summary>
	public static class ParticleSettingsDiff
	{
		/// <summary>True when any structural field differs between the two DTOs.</summary>
		public static bool RequiresRebuild(ParticleSystemSettings current, ParticleSystemSettings next)
		{
			if (ReferenceEquals(current, next))
				return false;
			if (current == null || next == null)
				return true;

			// Pool capacity / structural main settings.
			if (current.Main.MaxParticles != next.Main.MaxParticles
				|| current.Main.SimulationSpace != next.Main.SimulationSpace
				|| current.Main.FixedStepHz != next.Main.FixedStepHz
				|| current.Main.RandomSeed != next.Main.RandomSeed)
				return true;

			// Module enable toggles change the field layout.
			if (current.Emission.Enabled != next.Emission.Enabled
				|| current.Shape.Enabled != next.Shape.Enabled
				|| current.ColorOverLifetime.Enabled != next.ColorOverLifetime.Enabled
				|| current.SizeOverLifetime.Enabled != next.SizeOverLifetime.Enabled
				|| current.RotationOverLifetime.Enabled != next.RotationOverLifetime.Enabled
				|| current.VelocityOverLifetime.Enabled != next.VelocityOverLifetime.Enabled
				|| current.ForceOverLifetime.Enabled != next.ForceOverLifetime.Enabled
				|| current.LimitVelocity.Enabled != next.LimitVelocity.Enabled
				|| current.Noise.Enabled != next.Noise.Enabled
				|| current.InheritVelocity.Enabled != next.InheritVelocity.Enabled
				|| current.ColorBySpeed.Enabled != next.ColorBySpeed.Enabled
				|| current.SizeBySpeed.Enabled != next.SizeBySpeed.Enabled
				|| current.RotationBySpeed.Enabled != next.RotationBySpeed.Enabled
				|| current.TextureSheetAnimation.Enabled != next.TextureSheetAnimation.Enabled
				|| current.ExternalForces.Enabled != next.ExternalForces.Enabled
				|| current.Collision.Enabled != next.Collision.Enabled
				|| current.SubEmitters.Enabled != next.SubEmitters.Enabled
				|| current.Lights.Enabled != next.Lights.Enabled
				|| current.Renderer.Enabled != next.Renderer.Enabled)
				return true;

			return false;
		}

		/// <summary>
		/// Copy the hot-safe (non-structural) values from <paramref name="source"/> onto
		/// <paramref name="target"/> in place. Call only when <see cref="RequiresRebuild"/>
		/// is false. Because the emitter reads settings live each tick, copying the values
		/// into the shared DTO is sufficient for them to take effect next tick.
		/// </summary>
		public static void ApplyHotValues(ParticleSystemSettings target, ParticleSystemSettings source)
		{
			// Main: everything except the structural fields.
			target.Main.Duration = source.Main.Duration;
			target.Main.Looping = source.Main.Looping;
			target.Main.Prewarm = source.Main.Prewarm;
			target.Main.StartLifetime = source.Main.StartLifetime;
			target.Main.StartSpeed = source.Main.StartSpeed;
			target.Main.StartSize = source.Main.StartSize;
			target.Main.StartRotation = source.Main.StartRotation;
			target.Main.StartColor = source.Main.StartColor;
			target.Main.StartColorIntensity = source.Main.StartColorIntensity;
			target.Main.GravityModifier = source.Main.GravityModifier;
			target.Main.EmitterPosition = source.Main.EmitterPosition;
			target.Main.EmitterScale = source.Main.EmitterScale;
			target.Main.ParallelUpdaters = source.Main.ParallelUpdaters;

			// Emission payload (rates + bursts; Enabled is structural — preserved).
			{
				bool enabled = target.Emission.Enabled;
				target.Emission = source.Emission;
				target.Emission.Enabled = enabled;
			}

			// Shape payload (Enabled preserved).
			{
				bool enabled = target.Shape.Enabled;
				target.Shape = source.Shape;
				target.Shape.Enabled = enabled;
			}

			// Over-lifetime module payloads (Enabled preserved on each).
			CopyModulePayload(ref target.ColorOverLifetime, source.ColorOverLifetime);
			CopyModulePayload(ref target.SizeOverLifetime, source.SizeOverLifetime);
			CopyModulePayload(ref target.RotationOverLifetime, source.RotationOverLifetime);
			CopyModulePayload(ref target.VelocityOverLifetime, source.VelocityOverLifetime);
			CopyModulePayload(ref target.ForceOverLifetime, source.ForceOverLifetime);
			CopyModulePayload(ref target.LimitVelocity, source.LimitVelocity);
			CopyModulePayload(ref target.Noise, source.Noise);
			CopyModulePayload(ref target.InheritVelocity, source.InheritVelocity);
			CopyModulePayload(ref target.ColorBySpeed, source.ColorBySpeed);
			CopyModulePayload(ref target.SizeBySpeed, source.SizeBySpeed);
			CopyModulePayload(ref target.RotationBySpeed, source.RotationBySpeed);
			CopyModulePayload(ref target.TextureSheetAnimation, source.TextureSheetAnimation);
			CopyModulePayload(ref target.ExternalForces, source.ExternalForces);
			CopyModulePayload(ref target.Collision, source.Collision);
			// SubEmitters: Enabled is structural (checked above); the bindings list is
			// reference-copied (children rebuild on next Play).
			target.SubEmitters.Bindings = source.SubEmitters.Bindings;

			// Lights payload (Enabled preserved).
			{
				bool enabled = target.Lights.Enabled;
				target.Lights = source.Lights;
				target.Lights.Enabled = enabled;
			}

			// Renderer payload (Enabled preserved).
			{
				bool enabled = target.Renderer.Enabled;
				target.Renderer = source.Renderer;
				target.Renderer.Enabled = enabled;
			}
		}

		// The module settings structs all start with `bool Enabled` followed by payload.
		// Each overload copies the source into the target, then restores the target's
		// Enabled flag (module enable/disable is a structural change handled by rebuild).
		private static void CopyModulePayload(ref ColorOverLifetimeSettings target, ColorOverLifetimeSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref SizeOverLifetimeSettings target, SizeOverLifetimeSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref RotationOverLifetimeSettings target, RotationOverLifetimeSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref VelocityOverLifetimeSettings target, VelocityOverLifetimeSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref ForceOverLifetimeSettings target, ForceOverLifetimeSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref LimitVelocitySettings target, LimitVelocitySettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref NoiseSettings target, NoiseSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref InheritVelocitySettings target, InheritVelocitySettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref ColorBySpeedSettings target, ColorBySpeedSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref SizeBySpeedSettings target, SizeBySpeedSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref RotationBySpeedSettings target, RotationBySpeedSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref TextureSheetAnimationSettings target, TextureSheetAnimationSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref ExternalForcesSettings target, ExternalForcesSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
		private static void CopyModulePayload(ref CollisionSettings target, CollisionSettings source)
		{
			bool enabled = target.Enabled; target = source; target.Enabled = enabled;
		}
	}
}
