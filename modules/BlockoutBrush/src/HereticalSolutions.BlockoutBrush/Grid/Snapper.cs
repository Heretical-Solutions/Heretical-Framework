using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Grid + geometric snapping.</summary>
    public sealed class Snapper
    {
        public GridSettings Grid { get; }

        public Snapper(GridSettings grid) { Grid = grid; }

        public Vector3 SnapPoint(Vector3 p) => Grid.Snap(p);

        /// <summary>
        /// Snap to vertices of other brushes. Wound polygons come from
        /// the shared WindingCache (brushes are effectively immutable), so
        /// repeated drag-frame queries on unmodified brushes are cheap.
        /// </summary>
        public bool TrySnapToBrushVertex(
            Vector3 point, IEnumerable<Brush> others, float radius, out Vector3 snapped)
        {
            snapped = point;
            float best = radius * radius;
            bool found = false;
            foreach (var brush in others)
            {
                // Cheap AABB reject before touching polygons.
                var bounds = Measurement.Measure(brush);
                var clamped = Vector3.Clamp(point, bounds.Min, bounds.Max);
                if (Vector3.DistanceSquared(point, clamped) > best) continue;

                foreach (var poly in WindingCache.Wind(brush))
                    foreach (var v in poly.Points)
                    {
                        float d = Vector3.DistanceSquared(point, v);
                        if (d < best) { best = d; snapped = v; found = true; }
                    }
            }
            return found;
        }

        public Vector3 SnapTranslation(Vector3 delta) => Grid.Snap(delta);
        public float SnapRotation(float degrees) => Grid.SnapAngle(degrees);
    }
}
