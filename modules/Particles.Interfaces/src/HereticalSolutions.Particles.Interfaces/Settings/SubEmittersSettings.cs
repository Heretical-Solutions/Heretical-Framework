using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Trigger for a sub-emitter.
	/// </summary>
	public enum SubEmitterTrigger
	{
		/// <summary>Spawn a child burst at each particle's death position.</summary>
		OnDeath,

		/// <summary>Spawn a child burst at each particle's spawn position (birth).</summary>
		OnBirth,
	}

	/// <summary>
	/// A single sub-emitter binding: a child effect definition fired on a trigger.
	/// The child is a full <see cref="ParticleSystemSettings"/> (embedded effect).
	/// </summary>
	[Serializable]
	public sealed class SubEmitterBinding
	{
		public SubEmitterTrigger Trigger = SubEmitterTrigger.OnDeath;

		/// <summary>The child effect to fire. Null = no-op.</summary>
		public ParticleSystemSettings Child;

		/// <summary>Particles spawned per trigger event (overrides the child's own burst).</summary>
		public int BurstCount = 8;
	}

	/// <summary>
	/// Sub-emitters module: a list of child effects fired on particle triggers
	/// (death / birth). The instance manages child instances and pumps them.
	/// </summary>
	[Serializable]
	public struct SubEmittersSettings
	{
		public bool Enabled;

		/// <summary>The sub-emitter bindings.</summary>
		public SubEmitterBinding[] Bindings;

		public static SubEmittersSettings Default
		{
			get
			{
				return new SubEmittersSettings
				{
					Enabled = false,
					Bindings = new SubEmitterBinding[0],
				};
			}
		}
	}
}
