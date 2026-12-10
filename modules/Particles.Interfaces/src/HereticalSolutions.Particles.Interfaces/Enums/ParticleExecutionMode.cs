namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Where the particle simulation executes. See Docs/Particles/GPU_COMPUTE_DESIGN.md.
	/// </summary>
	public enum ParticleExecutionMode
	{
		/// <summary>
		/// CPU simulation (default). Deterministic: same seed + fixed step ⇒ identical
		/// state, which is what Rewind relies on.
		/// </summary>
		Cpu,

		/// <summary>
		/// GPU compute simulation (optional, high particle counts). NOT deterministic —
		/// parallel float ordering + hash-based RNG differ from the CPU stream, so exact
		/// Rewind replay is not supported on this path.
		/// </summary>
		Gpu,
	}
}
