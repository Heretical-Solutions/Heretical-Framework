using System;
using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// A spline node. Tangents are stored as <b>Bezier control-point offsets</b>
	/// relative to <see cref="Position"/>, both pointing FORWARD along the curve
	/// direction (a smooth C1 node has <c>InTangent == OutTangent</c>). The
	/// Hermite derivative used in evaluation is 3 × offset. Plain data; all
	/// behaviour lives on the spline.
	/// </summary>
	[Serializable]
	public class SplineNode
	{
		public Vector3 Position;

		/// <summary>
		/// Bezier handle offset for the segment ENTERING this node. The handle
		/// sits at <c>Position + InTangent</c> and points forward along the
		/// curve direction. Convention: for a smooth (C1) node,
		/// <c>InTangent == OutTangent</c>.
		/// </summary>
		public Vector3 InTangent;

		/// <summary>Bezier handle offset for the segment LEAVING this node
		/// (handle at <c>Position + OutTangent</c>, pointing forward).</summary>
		public Vector3 OutTangent;

		public ETangentMode InMode = ETangentMode.Auto;

		public ETangentMode OutMode = ETangentMode.Auto;

		/// <summary>Rotation around the tangent, in radians (frames/sweeps).</summary>
		public float Roll;

		/// <summary>Uniform scale consumed by sweeps.</summary>
		public float Scale = 1f;

		public SplineNode Clone()
		{
			return new SplineNode
			{
				Position = Position,
				InTangent = InTangent,
				OutTangent = OutTangent,
				InMode = InMode,
				OutMode = OutMode,
				Roll = Roll,
				Scale = Scale
			};
		}
	}
}
