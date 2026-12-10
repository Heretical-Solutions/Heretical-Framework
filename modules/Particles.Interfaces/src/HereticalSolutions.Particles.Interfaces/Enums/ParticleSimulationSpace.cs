namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Coordinate space in which particles are simulated and stored.
	/// </summary>
	public enum ParticleSimulationSpace
	{
		/// <summary>Particles move with the emitter (emitter-relative storage).</summary>
		Local,

		/// <summary>Particles stay in world space once spawned (emitter motion leaves trails).</summary>
		World,
	}
}
