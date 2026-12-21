namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Confidence level of a single bone mapping, from strongest to weakest.
	/// </summary>
	/// <remarks>
	/// The declaration order doubles as the ranking used by the duplicate
	/// target collision resolution: a mapping with an earlier (stronger)
	/// confidence value always wins a contested target bone.
	/// </remarks>
	public enum EMappingConfidence
	{
		/// <summary>Set or confirmed by hand (preset, user edit); never overridden.</summary>
		Manual,

		/// <summary>Exact or normalized name match.</summary>
		High,

		/// <summary>Synonym table match.</summary>
		Medium,

		/// <summary>Structural (topology) match or ambiguous synonym fallback.</summary>
		Low,

		/// <summary>No mapping could be established; the target bone id is <c>null</c>.</summary>
		Unmapped
	}
}
