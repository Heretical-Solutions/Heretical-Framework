namespace HereticalSolutions.Splines
{
	/// <summary>
	/// How a node's tangent handle is interpreted / maintained.
	/// </summary>
	public enum ETangentMode
	{
		/// <summary>Handles are independent ("broken").</summary>
		Free,

		/// <summary>In/out handles are colinear; lengths are independent.</summary>
		Aligned,

		/// <summary>In/out handles are colinear and of equal length (smooth symmetric).</summary>
		Mirrored,

		/// <summary>Handles are computed automatically (Catmull-Rom-style)
		/// from neighbouring nodes; loop-aware.</summary>
		Auto,

		/// <summary>Handles are zeroed → the segment is linear on both sides.</summary>
		Linear
	}
}
