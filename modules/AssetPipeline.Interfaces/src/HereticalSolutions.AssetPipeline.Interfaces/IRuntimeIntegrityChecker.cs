namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Dev/CI invariant checker over the runtime asset manager:
	/// held refs == loaded payloads; dependency refcounts balance; no payload
	/// without a manifest entry; unmount names offenders. Violations are
	/// reported, never thrown — tests and CI assert on them.
	/// </summary>
	public interface IRuntimeIntegrityChecker
	{
		/// <summary>
		/// Verifies the runtime's invariants and returns true when they all hold.
		/// Otherwise <paramref name="violations"/> receives one human-readable
		/// entry per violation found (never null, never empty on failure).
		/// </summary>
		bool Verify(out string[] violations);
	}
}
