namespace HereticalSolutions.Particles
{
	/// <summary>
	/// How the system behaves when its bounds are outside the camera frustum (off-screen).
	/// Uses the emitter's bounds AABB (recomputed each step) tested against the camera.
	/// </summary>
	public enum ParticleCullingMode
	{
		/// <summary>Always simulate, even when off-screen.</summary>
		AlwaysSimulate,

		/// <summary>Pause simulation when off-screen (frozen; resumes when visible).</summary>
		PauseWhenOffscreen,

		/// <summary>Pause when off-screen, then catch up the missed time when visible again
		/// (re-simulates via the fixed-step accumulator).</summary>
		PauseAndCatchupWhenOffscreen,
	}
}
