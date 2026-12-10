namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Depth (clip-space Z) convention of the view-projection matrix a
	/// frustum is extracted from. Engine- and API-dependent.
	/// </summary>
	/// <remarks>
	/// D3D-style conventions map near to <c>z = 0</c>, far to <c>z = w</c>.
	/// OpenGL-style conventions map near to <c>z = -w</c>, far to <c>z = w</c>.
	/// Reversed-Z variants swap the near/far mapping (near at <c>w</c>, far
	/// at <c>0</c>) and assume the depth comparison is inverted accordingly
	/// (GreaterEqual instead of LessEqual). The convention only affects the
	/// near/far plane equations; left/right/top/bottom are identical.
	/// </remarks>
	public enum EClipSpaceConvention
	{
		/// <summary>
		/// Direct3D / Vulkan / Metal / Unity default: clip z in [0, w],
		/// z = 0 at the near plane, z = w at the far plane, LessEqual
		/// comparison.
		/// </summary>
		Direct3D = 0,

		/// <summary>
		/// Classic OpenGL: clip z in [-w, w], z = -w at the near plane,
		/// z = w at the far plane, LessEqual comparison.
		/// </summary>
		OpenGL = 1,

		/// <summary>
		/// Reversed-Z with a D3D-style projection: clip z = w at the near
		/// plane, z = 0 at the far plane, GreaterEqual comparison. Requires
		/// the projection matrix to be built for reversed-Z.
		/// </summary>
		Direct3DReversedZ = 2,

		/// <summary>
		/// Reversed-Z with an OpenGL-style projection: clip z = w at the
		/// near plane, z = -w at the far plane, GreaterEqual comparison.
		/// Requires the projection matrix to be built for reversed-Z.
		/// </summary>
		OpenGLReversedZ = 3,
	}
}
