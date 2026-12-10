using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Closest-point-on-spline query: coarse arc-length table scan followed by
	/// Newton–Raphson refinement with golden-section fallback.
	/// </summary>
	public static class ClosestPointQuery
	{
		private const int MAX_ITERATIONS = 16;

		private const float TOLERANCE = 1e-5f;

		public static SplineSample FindClosest(
			Spline spline,
			ArcLengthTable arcTable,
			Vector3 point)
		{
			// 1. Coarse: nearest table sample.
			arcTable.EnsureBuilt();

			var tValues = arcTable.TValues;

			float bestT = 0f;
			float bestDistSq = float.MaxValue;

			for (int i = 0; i < tValues.Count; i++)
			{
				Vector3 sample = spline.EvaluatePosition(tValues[i]);

				float distSq = Vector3.DistanceSquared(sample, point);

				if (distSq < bestDistSq)
				{
					bestDistSq = distSq;
					bestT = tValues[i];
				}
			}

			// 2. Refine: Newton–Raphson on the owning segment(s).
			var (seg, _) = spline.DecomposeT(bestT);

			float refinedT = RefineOnSegment(spline, seg, point, bestT);

			// Also check the neighbouring segment (the coarse sample may sit
			// on a boundary).
			if (spline.SegmentCount > 1)
			{
				int prevSeg = seg > 0
					? seg - 1
					: (spline.Closed ? spline.SegmentCount - 1 : 0);

				if (prevSeg != seg)
				{
					float altT = RefineOnSegment(spline, prevSeg, point, bestT);

					float distRefined = Vector3.DistanceSquared(
						spline.EvaluatePosition(refinedT), point);

					float distAlt = Vector3.DistanceSquared(
						spline.EvaluatePosition(altT), point);

					if (distAlt < distRefined)
					{
						refinedT = altT;
					}
				}
			}

			return spline.Sample(refinedT);
		}

		private static float RefineOnSegment(
			Spline spline,
			int segmentIndex,
			Vector3 point,
			float seedT)
		{
			int segmentCount = spline.SegmentCount;

			float tSeg0 = (float)segmentIndex / segmentCount;
			float tSeg1 = (float)(segmentIndex + 1) / segmentCount;

			float t = System.Math.Clamp(seedT, tSeg0, tSeg1);

			// Newton–Raphson on f(t) = ⟨P(t)−q, P′(t)⟩ = 0.
			for (int iter = 0; iter < MAX_ITERATIONS; iter++)
			{
				Vector3 pos = spline.EvaluatePosition(t);
				Vector3 d1 = spline.EvaluateTangentRaw(t);

				Vector3 diff = pos - point;

				float f = Vector3.Dot(diff, d1);

				if (System.Math.Abs(f) < TOLERANCE)
				{
					break;
				}

				// f′(t) = ⟨P′, P′⟩ + ⟨P−q, P″⟩. Approximate P″ via finite
				// difference of P′.
				float d1LenSq = d1.LengthSquared();

				if (d1LenSq < 1e-10f)
				{
					break;
				}

				float dt = 1e-4f;
				Vector3 d1Ahead = spline.EvaluateTangentRaw(
					System.Math.Clamp(t + dt, tSeg0, tSeg1));
				Vector3 d2Approx = (d1Ahead - d1) / dt;

				float fPrime = d1LenSq + Vector3.Dot(diff, d2Approx);

				if (System.Math.Abs(fPrime) < 1e-10f)
				{
					break;
				}

				float tNew = t - f / fPrime;

				tNew = System.Math.Clamp(tNew, tSeg0, tSeg1);

				if (System.Math.Abs(tNew - t) < TOLERANCE)
				{
					t = tNew;
					break;
				}

				t = tNew;
			}

			// Golden-section polish to guarantee convergence to a local min.
			return GoldenSection(spline, tSeg0, tSeg1, point, t);
		}

		private static float GoldenSection(
			Spline spline,
			float a,
			float b,
			Vector3 point,
			float center)
		{
			const float invPhi = 0.6180339887498948f; // (√5−1)/2

			// Bracket around the Newton result — the full owning segment,
			// clamped to the seed bracket. (Segment-local minimization; the
			// coarse table scan already localized the query globally.)
			float lo = a;
			float hi = b;

			float c = hi - invPhi * (hi - lo);
			float d = lo + invPhi * (hi - lo);

			float fc = DistanceSqAt(spline, c, point);
			float fd = DistanceSqAt(spline, d, point);

			for (int i = 0; i < MAX_ITERATIONS; i++)
			{
				if (System.Math.Abs(hi - lo) < TOLERANCE)
				{
					break;
				}

				if (fc < fd)
				{
					hi = d;
					d = c;
					fd = fc;
					c = hi - invPhi * (hi - lo);
					fc = DistanceSqAt(spline, c, point);
				}
				else
				{
					lo = c;
					c = d;
					fc = fd;
					d = lo + invPhi * (hi - lo);
					fd = DistanceSqAt(spline, d, point);
				}
			}

			return (lo + hi) * 0.5f;
		}

		private static float DistanceSqAt(Spline spline, float t, Vector3 point)
		{
			return Vector3.DistanceSquared(spline.EvaluatePosition(t), point);
		}
	}
}
