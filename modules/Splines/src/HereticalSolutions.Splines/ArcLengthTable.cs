using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Adaptive arc-length parameterization table. Maps t ↔ distance.
	/// Rebuilt lazily when the spline version changes.
	/// </summary>
	public sealed class ArcLengthTable
	{
		private const float FLATNESS_TOLERANCE = 1e-3f;

		private const int MAX_DEPTH = 8;

		private const int MIN_STEPS_PER_SEGMENT = 8;

		private readonly Spline _spline;

		private float[] _cumulativeLengths;

		private float[] _tValues;

		private uint _builtVersion = uint.MaxValue;

		public float TotalLength { get; private set; }

		public int SampleCount => _cumulativeLengths?.Length ?? 0;

		public ArcLengthTable(Spline spline)
		{
			_spline = spline;
		}

		public void EnsureBuilt()
		{
			if (_builtVersion == _spline.Version && _cumulativeLengths != null)
			{
				return;
			}

			Build();

			_builtVersion = _spline.Version;
		}

		private void Build()
		{
			var lengths = new List<float>(256);
			var ts = new List<float>(256);

			lengths.Add(0f);
			ts.Add(0f);

			int segmentCount = _spline.SegmentCount;

			for (int seg = 0; seg < segmentCount; seg++)
			{
				_spline.GetSegmentHermite(
					seg,
					out Vector3 p0, out Vector3 m0,
					out Vector3 p1, out Vector3 m1);

				float t0 = (float)seg / segmentCount;
				float t1 = (float)(seg + 1) / segmentCount;

				BuildSegment(p0, m0, p1, m1, t0, t1, lengths, ts);
			}

			_cumulativeLengths = lengths.ToArray();
			_tValues = ts.ToArray();

			TotalLength = _cumulativeLengths[_cumulativeLengths.Length - 1];
		}

		private void BuildSegment(
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			float t0, float t1,
			List<float> lengths,
			List<float> ts)
		{
			// Seed with a coarse polyline, then refine each interval adaptively.
			Vector3 prevPos = SplineSegmentEvaluator.EvaluatePosition(
				p0, m0, p1, m1, 0f);

			for (int i = 1; i <= MIN_STEPS_PER_SEGMENT; i++)
			{
				float u1 = (float)i / MIN_STEPS_PER_SEGMENT;
				float u0 = (float)(i - 1) / MIN_STEPS_PER_SEGMENT;

				Vector3 pos1 = SplineSegmentEvaluator.EvaluatePosition(
					p0, m0, p1, m1, u1);

				float baseLen = lengths[lengths.Count - 1];

				SubdivideInterval(
					p0, m0, p1, m1,
					u0, u1, prevPos, pos1,
					t0, t1,
					0,
					baseLen,
					lengths, ts);

				prevPos = pos1;
			}
		}

		private void SubdivideInterval(
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			float u0, float u1,
			Vector3 pos0, Vector3 pos1,
			float t0, float t1,
			int depth,
			float baseLength,
			List<float> lengths,
			List<float> ts)
		{
			float uMid = (u0 + u1) * 0.5f;

			Vector3 posMid = SplineSegmentEvaluator.EvaluatePosition(
				p0, m0, p1, m1, uMid);

			float chord = Vector3.Distance(pos0, pos1);
			float polyline =
				Vector3.Distance(pos0, posMid) + Vector3.Distance(posMid, pos1);

			if (polyline - chord < FLATNESS_TOLERANCE || depth >= MAX_DEPTH)
			{
				// Accept: append the midpoint and endpoint.
				// u is [0,1] over the whole segment; t0 is the segment's
				// global start, (t1-t0) its global span.
				float tSegSpan = t1 - t0;

				lengths.Add(baseLength + Vector3.Distance(pos0, posMid));
				ts.Add(t0 + uMid * tSegSpan);

				lengths.Add(baseLength + polyline);
				ts.Add(t0 + u1 * tSegSpan);

				return;
			}

			// Recurse into both halves.
			float leftBase = baseLength;

			SubdivideInterval(
				p0, m0, p1, m1,
				u0, uMid, pos0, posMid,
				t0, t1,
				depth + 1,
				leftBase,
				lengths, ts);

			float midLen = lengths[lengths.Count - 1];

			SubdivideInterval(
				p0, m0, p1, m1,
				uMid, u1, posMid, pos1,
				t0, t1,
				depth + 1,
				midLen,
				lengths, ts);
		}

		/// <summary>Arc length at parameter t.</summary>
		public float GetDistanceAtT(float t)
		{
			EnsureBuilt();

			t = System.Math.Clamp(t, 0f, 1f);

			int i = FindTIndex(t);

			if (i >= _tValues.Length - 1)
			{
				return TotalLength;
			}

			float ta = _tValues[i];
			float tb = _tValues[i + 1];
			float da = _cumulativeLengths[i];
			float db = _cumulativeLengths[i + 1];

			if (tb - ta < 1e-8f)
			{
				return da;
			}

			float lerp = (t - ta) / (tb - ta);

			return da + (db - da) * lerp;
		}

		/// <summary>Parameter t at arc length <paramref name="distance"/>.</summary>
		public float GetTAtDistance(float distance)
		{
			EnsureBuilt();

			distance = System.Math.Clamp(distance, 0f, TotalLength);

			int i = FindDistanceIndex(distance);

			if (i >= _cumulativeLengths.Length - 1)
			{
				return 1f;
			}

			float da = _cumulativeLengths[i];
			float db = _cumulativeLengths[i + 1];
			float ta = _tValues[i];
			float tb = _tValues[i + 1];

			if (db - da < 1e-8f)
			{
				return ta;
			}

			float lerp = (distance - da) / (db - da);

			return ta + (tb - ta) * lerp;
		}

		/// <summary>Sampled t values (for frame transport).</summary>
		public IReadOnlyList<float> TValues
		{
			get
			{
				EnsureBuilt();
				return _tValues;
			}
		}

		/// <summary>Sampled cumulative lengths (for frame transport).</summary>
		public IReadOnlyList<float> CumulativeLengths
		{
			get
			{
				EnsureBuilt();
				return _cumulativeLengths;
			}
		}

		private int FindTIndex(float t)
		{
			int lo = 0;
			int hi = _tValues.Length - 1;

			while (lo < hi - 1)
			{
				int mid = (lo + hi) >> 1;

				if (_tValues[mid] <= t)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		private int FindDistanceIndex(float distance)
		{
			int lo = 0;
			int hi = _cumulativeLengths.Length - 1;

			while (lo < hi - 1)
			{
				int mid = (lo + hi) >> 1;

				if (_cumulativeLengths[mid] <= distance)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}
	}
}
