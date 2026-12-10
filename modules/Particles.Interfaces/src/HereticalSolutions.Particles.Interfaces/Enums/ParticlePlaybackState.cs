namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Playback state of a particle system instance.
	/// </summary>
	public enum ParticlePlaybackState
	{
		/// <summary>Not emitting and no live particles. Initial state.</summary>
		Stopped,

		/// <summary>Advancing simulation on Tick.</summary>
		Playing,

		/// <summary>Frozen; Tick accumulates no time. Resume continues from the same state.</summary>
		Paused,
	}
}
