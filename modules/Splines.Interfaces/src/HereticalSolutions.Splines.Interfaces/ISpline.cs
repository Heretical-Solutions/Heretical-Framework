using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// A 3D spline built from nodes with Bezier tangent handles.
	/// </summary>
	public interface ISpline
	{
		#region Structure

		int NodeCount { get; }

		bool Closed { get; }

		/// <summary>NodeCount - 1 for open splines, NodeCount when Closed.</summary>
		int SegmentCount { get; }

		/// <summary>Bumped on every structural change (cache dirty tracking).</summary>
		uint Version { get; }

		/// <summary>Returns a copy of the node at <paramref name="index"/>.</summary>
		SplineNode GetNode(int index);

		void SetNode(int index, SplineNode node);

		void SetNodePosition(int index, Vector3 position);

		void SetNodeTangents(int index, Vector3 inTangent, Vector3 outTangent);

		void SetNodeRoll(int index, float roll);

		void SetNodeScale(int index, float scale);

		void SetClosed(bool closed);

		int InsertNode(int segmentIndex, float localT);

		void AddNode(SplineNode node);

		void RemoveNode(int index);

		#endregion

		#region Direct evaluation (parameter space)

		Vector3 EvaluatePosition(float t);

		/// <summary>Normalized dP/dt.</summary>
		Vector3 EvaluateTangent(float t);

		/// <summary>κ(t) = |P′×P″| / |P′|³.</summary>
		float EvaluateCurvature(float t);

		(int segment, float localT) DecomposeT(float t);

		#endregion

		#region Arc-length parameterization

		float Length { get; }

		float GetDistanceAtT(float t);

		float GetTAtDistance(float distance);

		/// <summary>nd ∈ [0, 1].</summary>
		float GetTAtNormalizedDistance(float normalizedDistance);

		#endregion

		#region Full samples (position + parallel-transport frames + channels)

		SplineSample Sample(float t);

		SplineSample SampleAtDistance(float distance);

		SplineSample SampleAtNormalizedDistance(float normalizedDistance);

		void SampleRange(float t0, float t1, int count, IList<SplineSample> results);

		#endregion

		#region Queries

		SplineSample ClosestPoint(Vector3 point);

		Bounds3 GetBounds();

		void Resample(int segmentSubdivisions, IList<Vector3> polyline);

		#endregion
	}
}
