using System;
using System.Numerics;
using HereticalSolutions.Math;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Measurement/dimension data for selections.</summary>
    public static class Measurement
    {
        /// <summary>World AABB of a brush (from its wound polygons).</summary>
        public static Bounds3 Measure(Brush brush)
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var poly in WindingCache.Wind(brush))
                foreach (var p in poly.Points)
                {
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
            return new Bounds3 { Min = min, Max = max };
        }

        public static Vector3 Dimensions(Brush brush)
        {
            var b = Measure(brush);
            return b.Max - b.Min;
        }

        /// <summary>
        /// Signed volume of a convex brush as the tetrahedron sum over its
        /// wound (outward-CCW) polygons. Positive for a valid brush; used to
        /// cross-check CSG backends.
        /// </summary>
        public static float Volume(Brush brush)
        {
            float volume = 0f;
            var seen = new System.Collections.Generic.List<BrushPlane>();
            foreach (var poly in WindingCache.Wind(brush))
            {
                // Redundant coplanar planes (e.g. BSP intersect keeps both
                // operands' duplicate faces) would count a face twice; only
                // each distinct outward plane contributes.
                bool duplicate = false;
                foreach (var p in seen)
                    if (Vector3.Dot(p.Normal, poly.Face.Plane.Normal) > 0.9999f &&
                        MathF.Abs(p.Distance - poly.Face.Plane.Distance) < 1e-4f)
                    {
                        duplicate = true;
                        break;
                    }
                if (duplicate) continue;
                seen.Add(poly.Face.Plane);

                var pts = poly.Points;
                if (pts.Count < 3) continue;
                var p0 = pts[0];
                for (int i = 1; i < pts.Count - 1; i++)
                    volume += Vector3.Dot(p0, Vector3.Cross(pts[i], pts[i + 1])) / 6f;
            }
            return volume;
        }

        /// <summary>Total volume of a brush list (non-overlapping pieces).</summary>
        public static float Volume(System.Collections.Generic.IReadOnlyList<Brush> brushes)
        {
            float volume = 0f;
            for (int i = 0; i < brushes.Count; i++) volume += Volume(brushes[i]);
            return volume;
        }
    }
}
