namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A per-fixed-step module that mutates alive particles. Runs during the
	/// ApplyUpdaters pipeline phase, after integration and aging, before spawn.
	/// Implementations must be allocation-free and deterministic given the same pool
	/// state and <c>dt</c>.
	/// </summary>
	public interface IParticleUpdater : IParticleModule
	{
		/// <summary>
		/// Process all alive particles. <paramref name="count"/> is the alive count at
		/// the start of the step; iterate [0, count). Do not spawn/kill here — killing
		/// is handled by the aging pass.
		/// </summary>
		void Update(ParticlePool pool, int count, float dt, float totalTime);

		/// <summary>
		/// Process a contiguous index range [start, end) of alive particles. Used by the
		/// opt-in parallel execution path (each partition is a disjoint range, so this is
		/// safe to call concurrently). Default implementers forward to a per-index loop;
		/// the emitter calls this only when ParallelUpdaters is enabled.
		/// </summary>
		void UpdateRange(ParticlePool pool, int start, int end, float dt, float totalTime);
	}
}
