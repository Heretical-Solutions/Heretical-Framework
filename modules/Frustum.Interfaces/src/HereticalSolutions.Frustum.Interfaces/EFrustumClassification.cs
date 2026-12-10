namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Result of classifying a geometric primitive against a frustum.
	/// </summary>
	/// <remarks>
	/// Classification is conservative: a volume that may be (even partially)
	/// visible is NEVER reported as <see cref="Outside"/>. Reporting
	/// <see cref="Intersecting"/> for a volume that is actually fully outside
	/// (a false positive) is acceptable.
	/// </remarks>
	public enum EFrustumClassification
	{
		/// <summary>
		/// The primitive lies completely outside the frustum. Guaranteed to
		/// be invisible.
		/// </summary>
		Outside = 0,

		/// <summary>
		/// The primitive intersects the frustum boundary (or the test could
		/// not rule visibility out). Potentially visible.
		/// </summary>
		Intersecting = 1,

		/// <summary>
		/// The primitive lies completely inside the frustum.
		/// </summary>
		Inside = 2,
	}
}
