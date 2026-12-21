namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// How a key's in/out tangents are derived.
	/// </summary>
	public enum ETangentMode
	{
		/// <summary>Stored tangents are used verbatim (never auto-solved).</summary>
		Free,

		/// <summary>Both tangents are forced to zero (stepped-smooth hold).</summary>
		Flat,

		/// <summary>
		/// Out-tangent is the slope toward the next key, in-tangent is the
		/// slope from the previous key (one-sided at endpoints).
		/// </summary>
		Linear,

		/// <summary>
		/// Catmull-Rom-style tangent through the neighbouring keys;
		/// one-sided linear at the open endpoints.
		/// </summary>
		Auto
	}
}
