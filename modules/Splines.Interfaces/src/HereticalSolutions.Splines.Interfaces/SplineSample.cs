using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// A fully-resolved sample on a spline: position, orthonormal frame,
	/// arc-length parameterization and interpolated node channels.
	/// </summary>
	public readonly struct SplineSample
	{
		public readonly Vector3 Position;

		public readonly Vector3 Tangent;

		public readonly Vector3 Normal;

		public readonly Vector3 Binormal;

		/// <summary>Global curve parameter ∈ [0, 1].</summary>
		public readonly float T;

		/// <summary>Arc length from the spline start.</summary>
		public readonly float Distance;

		/// <summary>Distance / Length ∈ [0, 1].</summary>
		public readonly float NormalizedDistance;

		public readonly int SegmentIndex;

		/// <summary>κ = |dT/ds|.</summary>
		public readonly float Curvature;

		/// <summary>Interpolated node roll (radians) at this sample.</summary>
		public readonly float Roll;

		/// <summary>Interpolated node scale at this sample.</summary>
		public readonly float Scale;

		public SplineSample(
			Vector3 position,
			Vector3 tangent,
			Vector3 normal,
			Vector3 binormal,
			float t,
			float distance,
			float normalizedDistance,
			int segmentIndex,
			float curvature,
			float roll,
			float scale)
		{
			Position = position;
			Tangent = tangent;
			Normal = normal;
			Binormal = binormal;
			T = t;
			Distance = distance;
			NormalizedDistance = normalizedDistance;
			SegmentIndex = segmentIndex;
			Curvature = curvature;
			Roll = roll;
			Scale = scale;
		}
	}
}
