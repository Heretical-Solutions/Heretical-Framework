using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Plane-set -> wound face polygons. For each face: start from a large
    /// quad on the face plane, clip it against every other plane
    /// (Sutherland-Hodgman), then order the survivors.
    /// </summary>
    public static class WindingSolver
    {
        private const float BaseQuadSize = 4096f;

        public static List<FacePolygon> Wind(Brush brush)
        {
            var faces = brush.Faces;
            var result = new List<FacePolygon>(faces.Count);

            // Heuristic quad scale from brush extent estimate.
            float scale = BaseQuadSize;

            for (int i = 0; i < faces.Count; i++)
            {
                var face = faces[i];
                var poly = InitialQuad(face.Plane, scale);

                for (int j = 0; j < faces.Count && poly.Count > 0; j++)
                {
                    if (i == j) continue;
                    poly = ClipByPlane(poly, faces[j].Plane);
                }

                if (poly.Count >= 3)
                    result.Add(new FacePolygon(face, Order(poly, face.Plane.Normal)));
            }
            return result;
        }

        private static List<Vector3> InitialQuad(BrushPlane plane, float s)
        {
            plane.ComputeBasis(out var u, out var v);
            var c = plane.Normal * plane.Distance;
            return new List<Vector3> { c - u * s - v * s, c + u * s - v * s, c + u * s + v * s, c - u * s + v * s };
        }

        public static List<Vector3> ClipByPlane(List<Vector3> poly, BrushPlane plane)
        {
            var output = new List<Vector3>(poly.Count + 1);
            if (poly.Count == 0) return output;

            var prev = poly[poly.Count - 1];
            float prevD = plane.SignedDistanceTo(prev);
            bool prevIn = prevD <= BrushEpsilon.Distance;

            for (int i = 0; i < poly.Count; i++)
            {
                var cur = poly[i];
                float curD = plane.SignedDistanceTo(cur);
                bool curIn = curD <= BrushEpsilon.Distance;

                if (curIn != prevIn)
                {
                    float t = prevD / (prevD - curD);
                    output.Add(prev + (cur - prev) * t);
                }
                if (curIn) output.Add(cur);

                prev = cur; prevD = curD; prevIn = curIn;
            }
            return output;
        }

        /// <summary>Sort points CCW around the face normal and deduplicate.</summary>
        private static List<Vector3> Order(List<Vector3> pts, Vector3 normal)
        {
            // Sutherland-Hodgman output is ordered; duplicates can only be
            // adjacent (including the wrap-around pair) — O(n) dedup.
            var clean = new List<Vector3>(pts.Count);
            foreach (var p in pts)
                if (clean.Count == 0 ||
                    Vector3.DistanceSquared(p, clean[clean.Count - 1]) >= BrushEpsilon.Vertex * BrushEpsilon.Vertex)
                    clean.Add(p);
            if (clean.Count > 1 &&
                Vector3.DistanceSquared(clean[0], clean[clean.Count - 1]) < BrushEpsilon.Vertex * BrushEpsilon.Vertex)
                clean.RemoveAt(clean.Count - 1);
            if (clean.Count < 3) return clean;

            var centroid = Vector3.Zero;
            foreach (var p in clean) centroid += p;
            centroid /= clean.Count;

            var refAxis = MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            var u = Vector3.Normalize(Vector3.Cross(refAxis, normal));
            var v = Vector3.Cross(normal, u);

            clean.Sort((a, b) =>
            {
                var da = a - centroid; var db = b - centroid;
                float aa = MathF.Atan2(Vector3.Dot(da, v), Vector3.Dot(da, u));
                float ab = MathF.Atan2(Vector3.Dot(db, v), Vector3.Dot(db, u));
                return aa.CompareTo(ab);
            });
            return clean;
        }
    }
}
