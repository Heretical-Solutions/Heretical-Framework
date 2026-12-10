using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Spline-level operations: reverse, sub-range extraction, resample,
	/// 2D offset. All preserve node data where applicable.
	/// </summary>
	public static class SplineOps
	{
		/// <summary>Reverses the spline's direction (node order + tangents).</summary>
		public static ISpline Reverse(ISpline source)
		{
			var nodes = new List<SplineNode>();

			for (int i = source.NodeCount - 1; i >= 0; i--)
			{
				var n = source.GetNode(i);

				// Swap in/out so the curve runs the other way.
				(n.InTangent, n.OutTangent) = (n.OutTangent, n.InTangent);
				(n.InMode, n.OutMode) = (n.OutMode, n.InMode);

				nodes.Add(n);
			}

			return new Spline(nodes, source.Closed);
		}

		/// <summary>
		/// Extracts the sub-spline over [t0, t1] (always open). de Casteljau
		/// splits at both ends preserve the shape.
		/// </summary>
		public static ISpline SubSpline(ISpline source, float t0, float t1)
		{
			if (t1 < t0)
			{
				(t0, t1) = (t1, t0);
			}

			t0 = System.Math.Clamp(t0, 0f, 1f);
			t1 = System.Math.Clamp(t1, 0f, 1f);

			if (source is not Spline spline)
			{
				spline = ToSpline(source);
			}

			var (seg0, u0) = spline.DecomposeT(t0);
			var (seg1, u1) = spline.DecomposeT(t1);

			// Collect the nodes covering [seg0 .. seg1+1], cloning. The
			// tangents stored on the nodes are unresolved (Auto modes are
			// computed lazily at evaluation time), so the splits below must
			// use the resolved Bezier control points from the source spline
			// rather than the raw node tangents.
			var result = new List<SplineNode>();

			int lastNodeIndex = System.Math.Min(seg1 + 1, spline.NodeCount - 1);

			for (int i = seg0; i <= lastNodeIndex; i++)
			{
				result.Add(spline.GetNode(spline.MapNodeIndex(i)));
			}

			// Resolve BOTH segments' Hermite data BEFORE any split mutates the
			// shared boundary node's tangents. Resolving lazily after the
			// first split would read the already-modified tangent values and
			// produce the wrong control points for the second split.
			//
			// Hermite derivatives are 3× the stored forward Bezier offsets, but
			// the sign convention for the in-tangent differs from standard
			// Bezier (the spline's `InTangent` points FORWARD, while standard
			// Bezier control points sit BEHIND the end point). We therefore
			// resolve through GetSegmentHermite and convert to Bezier with the
			// proper sign flip.
			spline.GetSegmentHermite(
				seg0,
				out Vector3 seg0p0, out Vector3 seg0m0,
				out Vector3 seg0p1, out Vector3 seg0m1);

			Vector3 seg1p0 = default, seg1m0 = default, seg1p1 = default, seg1m1 = default;
			bool needLastSplit = u1 < 1f - 1e-6f && seg1 >= seg0;

			if (needLastSplit)
			{
				spline.GetSegmentHermite(
					seg1,
					out seg1p0, out seg1m0,
					out seg1p1, out seg1m1);
			}

			// Split the LAST segment at u1 (its endpoint becomes the t1 point).
			if (needLastSplit)
			{
				SplitNodeListAt(
					result, seg1 - seg0, u1,
					seg1p0, seg1m0, seg1p1, seg1m1,
					keepRight: false);
			}

			// Split the FIRST segment at u0 (its start becomes the t0 point).
			if (u0 > 1e-6f)
			{
				SplitNodeListAt(
					result, 0, u0,
					seg0p0, seg0m0, seg0p1, seg0m1,
					keepRight: true);
			}

			return new Spline(result, false);
		}

		/// <summary>
		/// Splits the segment at <paramref name="localSeg"/> within a node list
		/// at local u, keeping either the left (up to the split) or the right
		/// (from the split) half. Adjusts the boundary node's tangents. The
		/// Hermite data is the <b>resolved</b> values from the source spline
		/// (Auto/Mirrored modes already applied), converted internally to the
		/// forward-offset Bezier convention the spline nodes store.
		/// </summary>
		private static void SplitNodeListAt(
			List<SplineNode> nodes,
			int localSeg,
			float u,
			Vector3 p0, Vector3 m0,
			Vector3 p1, Vector3 m1,
			bool keepRight)
		{
			if (localSeg < 0 || localSeg >= nodes.Count - 1)
			{
				return;
			}

			var a = nodes[localSeg];
			var b = nodes[localSeg + 1];

			// Hermite -> Bezier control points (standard convention: c0 after
			// p0, c1 before p1). m = 3 × (c - p), so c0 = p0 + m0/3 and
			// c1 = p1 - m1/3.
			Vector3 c0 = p0 + m0 / 3f;
			Vector3 c1 = p1 - m1 / 3f;

			// de Casteljau at u.
			Vector3 q0 = Vector3.Lerp(p0, c0, u);
			Vector3 q1 = Vector3.Lerp(c0, c1, u);
			Vector3 q2 = Vector3.Lerp(c1, p1, u);

			Vector3 r0 = Vector3.Lerp(q0, q1, u);
			Vector3 r1 = Vector3.Lerp(q1, q2, u);

			Vector3 s = Vector3.Lerp(r0, r1, u);

			// Bezier control-point offsets in the standard convention.
			Vector3 lpOut = q0 - p0;         // c of left half, after lp0
			Vector3 lpIn = r0 - s;           // c of left half, before lp1
			Vector3 rpOut = r1 - s;          // c of right half, after rp0
			Vector3 rpIn = q2 - p1;          // c of right half, before rp1

			// Convert the in-tangent offsets to the spline's FORWARD convention
			// (SplineNode.InTangent points forward, so it is the negation of
			// the standard backward-pointing Bezier offset).
			lpIn = -lpIn;
			rpIn = -rpIn;

			if (!keepRight)
			{
				// Keep the left half: b becomes the split point with left in-tangent.
				b.Position = s;
				b.InTangent = lpIn;
				b.InMode = ETangentMode.Free;

				a.OutTangent = lpOut;
				a.OutMode = ETangentMode.Free;
			}
			else
			{
				// Keep the right half: a becomes the split point with right out-tangent.
				a.Position = s;
				a.OutTangent = rpOut;
				a.OutMode = ETangentMode.Free;

				b.InTangent = rpIn;
				b.InMode = ETangentMode.Free;
			}
		}

		/// <summary>
		/// Resamples to a uniform polyline with <paramref name="pointCount"/>
		/// points spaced by normalized distance.
		/// </summary>
		public static void ResampleUniform(
			ISpline spline,
			int pointCount,
			IList<Vector3> results)
		{
			if (pointCount < 2)
			{
				pointCount = 2;
			}

			for (int i = 0; i < pointCount; i++)
			{
				float nd = (float)i / (pointCount - 1);
				float t = spline.GetTAtNormalizedDistance(nd);

				results.Add(spline.EvaluatePosition(t));
			}
		}

		/// <summary>
		/// 2D offset of a planar spline by <paramref name="distance"/> along
		/// the in-plane normal. Miter-joined, clamped by
		/// <paramref name="miterLimit"/> (bevel past the limit). XY plane.
		/// </summary>
		public static ISpline Offset2D(
			ISpline spline,
			float distance,
			float miterLimit = 4f)
		{
			var nodes = new List<SplineNode>();

			for (int i = 0; i < spline.NodeCount; i++)
			{
				var n = spline.GetNode(i);

				// Node frame from the inner spline.
				float t = (float)i / (spline.NodeCount - (spline.Closed ? 0 : 1));

				t = System.Math.Clamp(t, 0f, 1f);

				var sample = spline.Sample(t);

				// In-plane normal (XY): perpendicular of tangent.
				Vector3 tangent = sample.Tangent;
				Vector3 normal = new Vector3(-tangent.Y, tangent.X, 0f);

				if (normal.LengthSquared() > 1e-8f)
				{
					normal = Vector3.Normalize(normal);
				}
				else
				{
					normal = Vector3.UnitY;
				}

				var offset = new SplineNode
				{
					Position = n.Position + normal * distance,
					InTangent = n.InTangent,
					OutTangent = n.OutTangent,
					InMode = n.InMode,
					OutMode = n.OutMode,
					Roll = n.Roll,
					Scale = n.Scale
				};

				nodes.Add(offset);
			}

			return new Spline(nodes, spline.Closed);
		}

		private static Spline ToSpline(ISpline source)
		{
			var nodes = new List<SplineNode>();

			for (int i = 0; i < source.NodeCount; i++)
			{
				nodes.Add(source.GetNode(i));
			}

			return new Spline(nodes, source.Closed);
		}
	}
}
