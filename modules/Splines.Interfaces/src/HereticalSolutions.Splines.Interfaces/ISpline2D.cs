using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Splines
{
	public enum EPlane2D
	{
		XY,

		XZ
	}

	/// <summary>
	/// A 2D spline embedded in a plane, backed by the 3D <see cref="ISpline"/>
	/// core. Node data is exposed as <see cref="Vector2"/> in plane space.
	/// </summary>
	public interface ISpline2D
	{
		EPlane2D Plane { get; }

		ISpline InnerSpline { get; }

		int NodeCount { get; }

		bool Closed { get; }

		uint Version { get; }

		void SetNodePosition(int index, Vector2 position);

		void SetNodeTangents(int index, Vector2 inTangent, Vector2 outTangent);

		void SetClosed(bool closed);

		/// <summary>Position in plane space.</summary>
		Vector2 EvaluatePosition(float t);

		/// <summary>Tangent in plane space (normalized).</summary>
		Vector2 EvaluateTangent(float t);

		/// <summary>In-plane normal (perpendicular of tangent).</summary>
		Vector2 EvaluateNormal(float t);

		float Length { get; }

		float GetTAtNormalizedDistance(float normalizedDistance);

		Vector2 ClosestPoint(Vector2 point);

		Bounds3 GetBounds();

		void Resample(int segmentSubdivisions, IList<Vector2> polyline);
	}
}
