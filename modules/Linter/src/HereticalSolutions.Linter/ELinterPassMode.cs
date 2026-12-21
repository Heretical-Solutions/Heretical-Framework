namespace HereticalSolutions.Linter
{
	/// <summary>
	/// Defines how the linter handles multiple passes.
	/// </summary>
	public enum ELinterPassMode
	{
		/// <summary>
		/// Run a fixed number of passes (FIXED_PASSES_COUNT).
		/// Fast but may not converge for complex formatting.
		/// </summary>
		FixedPasses,

		/// <summary>
		/// Keep running passes until no changes are detected.
		/// Slower but ensures formatting converges.
		/// </summary>
		UntilClean
	}
}