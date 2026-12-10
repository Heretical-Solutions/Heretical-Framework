using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Parallel-transport frames sampled along the spline arc-length table.
	/// Closed loops get the seam angle distributed evenly so the end frame
	/// matches the start frame (no twist discontinuity).
	/// </summary>
	public sealed class SplineFrameTable
	{
		private readonly Spline _spline;

		private readonly ArcLengthTable _arcTable;

		private Vector3[] _normals;

		private Vector3[] _binormals;

		private uint _builtVersion = uint.MaxValue;

		public SplineFrameTable(Spline spline, ArcLengthTable arcTable)
		{
			_spline = spline;
			_arcTable = arcTable;
		}

		public void EnsureBuilt()
		{
			if (_builtVersion == _spline.Version && _normals != null)
			{
				return;
			}

			Build();

			_builtVersion = _spline.Version;
		}

		private void Build()
		{
			_arcTable.EnsureBuilt();

			var tValues = _arcTable.TValues;
			int count = tValues.Count;

			_normals = new Vector3[count];
			_binormals = new Vector3[count];

			if (count == 0)
			{
				return;
			}

			// Seed frame.
			Vector3 t0 = _spline.EvaluateTangent(tValues[0]);
			Vector3 seedNormal = ComputeSeedNormal(t0);

			_normals[0] = seedNormal;
			_binormals[0] = Vector3.Normalize(Vector3.Cross(t0, seedNormal));

			// Parallel transport along the samples.
			for (int i = 1; i < count; i++)
			{
				Vector3 tangent = _spline.EvaluateTangent(tValues[i]);

				// Project previous normal onto the plane of the new tangent.
				Vector3 prevNormal = _normals[i - 1];

				Vector3 projected = prevNormal
					- tangent * Vector3.Dot(prevNormal, tangent);

				Vector3 normal = NumericsHelpers.SafeNormalize(
					projected,
					ComputeSeedNormal(tangent));

				_normals[i] = normal;
				_binormals[i] = Vector3.Normalize(
					Vector3.Cross(tangent, normal));
			}

			// Closed-loop seam fix: distribute the closure error.
			if (_spline.Closed && count > 2)
			{
				DistributeSeamError(tValues[0]);
			}
		}

		private void DistributeSeamError(float t0)
		{
			Vector3 startTangent = _spline.EvaluateTangent(t0);

			// Angle between transported-end normal and the seed normal,
			// measured around the start tangent.
			Vector3 endNormal = _normals[_normals.Length - 1];
			Vector3 seedNormal = _normals[0];

			float errorAngle = NumericsHelpers.SignedAngle(
				endNormal,
				seedNormal,
				startTangent);

			if (System.Math.Abs(errorAngle) < 1e-5f)
			{
				return;
			}

			int count = _normals.Length;

			for (int i = 1; i < count; i++)
			{
				float fraction = (float)i / (count - 1);
				float correction = -errorAngle * fraction;

				Vector3 tangent = _spline.EvaluateTangent(
					_arcTable.TValues[i]);

				var rot = Quaternion.CreateFromAxisAngle(tangent, correction);

				_normals[i] = Vector3.Transform(_normals[i], rot);
				_binormals[i] = Vector3.Transform(_binormals[i], rot);
			}
		}

		private Vector3 ComputeSeedNormal(Vector3 tangent)
		{
			// Pick a vector not parallel to the tangent.
			Vector3 up = Vector3.UnitY;

			if (System.Math.Abs(Vector3.Dot(tangent, up)) > 0.99f)
			{
				up = Vector3.UnitX;
			}

			Vector3 normal = up - tangent * Vector3.Dot(tangent, up);

			return NumericsHelpers.SafeNormalize(normal, Vector3.UnitZ);
		}

		/// <summary>
		/// Interpolates frames (normal + binormal) at parameter t.
		/// Applies per-node roll.
		/// </summary>
		public void GetFrame(
			float t,
			out Vector3 tangent,
			out Vector3 normal,
			out Vector3 binormal,
			out float roll,
			out float scale)
		{
			EnsureBuilt();

			tangent = _spline.EvaluateTangent(t);

			InterpolateFrame(t, out Vector3 n, out Vector3 b);

			// Interpolate roll/scale channels between bracketing nodes.
			InterpolateChannels(t, out roll, out scale);

			// Apply roll around the tangent.
			if (System.Math.Abs(roll) > 1e-6f)
			{
				var rollRot = Quaternion.CreateFromAxisAngle(tangent, roll);

				n = Vector3.Transform(n, rollRot);
				b = Vector3.Transform(b, rollRot);
			}

			normal = n;
			binormal = b;
		}

		private void InterpolateFrame(
			float t,
			out Vector3 normal,
			out Vector3 binormal)
		{
			var tValues = _arcTable.TValues;
			int count = tValues.Count;

			if (count == 0)
			{
				normal = Vector3.UnitY;
				binormal = Vector3.UnitZ;
				return;
			}

			if (count == 1 || t <= tValues[0])
			{
				normal = _normals[0];
				binormal = _binormals[0];
				return;
			}

			if (t >= tValues[count - 1])
			{
				normal = _normals[count - 1];
				binormal = _binormals[count - 1];
				return;
			}

			// Binary search for the bracketing samples.
			int lo = 0;
			int hi = count - 1;

			while (lo < hi - 1)
			{
				int mid = (lo + hi) >> 1;

				if (tValues[mid] <= t)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			float t0 = tValues[lo];
			float t1 = tValues[hi];

			float lerp = (t1 - t0) < 1e-8f ? 0f : (t - t0) / (t1 - t0);

			// Slerp the frames via quaternion between them.
			normal = Vector3.Normalize(
				Vector3.Lerp(_normals[lo], _normals[hi], lerp));
			binormal = Vector3.Normalize(
				Vector3.Lerp(_binormals[lo], _binormals[hi], lerp));
		}

		private void InterpolateChannels(float t, out float roll, out float scale)
		{
			var (seg, u) = _spline.DecomposeT(t);

			int ia = _spline.MapNodeIndex(seg);
			int ib = _spline.MapNodeIndex(seg + 1);

			var a = _spline.GetNode(ia);
			var b = _spline.GetNode(ib);

			// Roll: shortest-path angle interpolation.
			float delta = NumericsHelpers.DeltaAngle(a.Roll, b.Roll);

			roll = a.Roll + delta * u;
			scale = NumericsHelpers.LerpUnclamped(a.Scale, b.Scale, u);
		}

		public SplineSample Sample(float t)
		{
			EnsureBuilt();

			GetFrame(
				t,
				out Vector3 tangent,
				out Vector3 normal,
				out Vector3 binormal,
				out float roll,
				out float scale);

			Vector3 position = _spline.EvaluatePosition(t);

			var (seg, _) = _spline.DecomposeT(t);

			float curvature = _spline.EvaluateCurvature(t);

			float distance = _spline.GetDistanceAtT(t);
			float totalLength = _spline.Length;

			float normalizedDistance =
				totalLength > 1e-8f ? distance / totalLength : 0f;

			return new SplineSample(
				position,
				tangent,
				normal,
				binormal,
				t,
				distance,
				normalizedDistance,
				seg,
				curvature,
				roll,
				scale);
		}
	}
}
