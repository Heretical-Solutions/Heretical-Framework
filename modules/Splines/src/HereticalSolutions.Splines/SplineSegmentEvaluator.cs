using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Cubic Hermite segment evaluation. Tangents are Hermite derivatives
	/// (3 × the stored Bezier control-point offsets).
	/// </summary>
	public static class SplineSegmentEvaluator
	{
		public static Vector3 EvaluatePosition(
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			float u)
		{
			float u2 = u * u;
			float u3 = u2 * u;

			float h00 = 2f * u3 - 3f * u2 + 1f;
			float h10 = u3 - 2f * u2 + u;
			float h01 = -2f * u3 + 3f * u2;
			float h11 = u3 - u2;

			return h00 * p0 + h10 * m0 + h01 * p1 + h11 * m1;
		}

		/// <summary>Unnormalized first derivative dP/du.</summary>
		public static Vector3 EvaluateDerivative(
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			float u)
		{
			float u2 = u * u;

			float dh00 = 6f * u2 - 6f * u;
			float dh10 = 3f * u2 - 4f * u + 1f;
			float dh01 = -6f * u2 + 6f * u;
			float dh11 = 3f * u2 - 2f * u;

			return dh00 * p0 + dh10 * m0 + dh01 * p1 + dh11 * m1;
		}

		/// <summary>Second derivative d²P/du².</summary>
		public static Vector3 EvaluateSecondDerivative(
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			float u)
		{
			float d2h00 = 12f * u - 6f;
			float d2h10 = 6f * u - 4f;
			float d2h01 = -12f * u + 6f;
			float d2h11 = 6f * u - 2f;

			return d2h00 * p0 + d2h10 * m0 + d2h01 * p1 + d2h11 * m1;
		}

		/// <summary>κ(u) = |P′×P″| / |P′|³.</summary>
		public static float EvaluateCurvature(
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			float u)
		{
			Vector3 d1 = EvaluateDerivative(p0, m0, p1, m1, u);
			Vector3 d2 = EvaluateSecondDerivative(p0, m0, p1, m1, u);

			Vector3 cross = Vector3.Cross(d1, d2);

			float d1Len = d1.Length();

			if (d1Len < 1e-6f)
			{
				return 0f;
			}

			return cross.Length() / (d1Len * d1Len * d1Len);
		}

		/// <summary>
		/// de Casteljau split of a cubic Bezier segment at parameter u.
		/// Produces the two sub-segments as (left p0/tOut/tIn/p1, right …).
		/// Tangents are Bezier control-point <b>offsets</b>.
		/// </summary>
		public static void SplitBezier(
			Vector3 p0, Vector3 tOut0,
			Vector3 tIn1, Vector3 p1,
			float u,
			out Vector3 lp0, out Vector3 lpOut, out Vector3 lpIn, out Vector3 lp1,
			out Vector3 rp0, out Vector3 rpOut, out Vector3 rpIn, out Vector3 rp1)
		{
			Vector3 c0 = p0 + tOut0;   // Bezier control point after p0
			Vector3 c1 = p1 + tIn1;    // Bezier control point before p1

			Vector3 q0 = Vector3.Lerp(p0, c0, u);
			Vector3 q1 = Vector3.Lerp(c0, c1, u);
			Vector3 q2 = Vector3.Lerp(c1, p1, u);

			Vector3 r0 = Vector3.Lerp(q0, q1, u);
			Vector3 r1 = Vector3.Lerp(q1, q2, u);

			Vector3 s = Vector3.Lerp(r0, r1, u);

			lp0 = p0;
			lpOut = (q0 - p0);
			lpIn = (r0 - s);
			lp1 = s;

			rp0 = s;
			rpOut = (r1 - s);
			rpIn = (q2 - p1);
			rp1 = p1;
		}
	}
}
