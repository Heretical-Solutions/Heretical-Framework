namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Index of one of the six canonical frustum planes.
	/// </summary>
	public enum EFrustumPlane
	{
		/// <summary>Left clipping plane (normal points right, inward).</summary>
		Left = 0,

		/// <summary>Right clipping plane (normal points left, inward).</summary>
		Right = 1,

		/// <summary>Bottom clipping plane (normal points up, inward).</summary>
		Bottom = 2,

		/// <summary>Top clipping plane (normal points down, inward).</summary>
		Top = 3,

		/// <summary>Near clipping plane (normal points forward, inward).</summary>
		Near = 4,

		/// <summary>Far clipping plane (normal points backward, inward).</summary>
		Far = 5,
	}
}
