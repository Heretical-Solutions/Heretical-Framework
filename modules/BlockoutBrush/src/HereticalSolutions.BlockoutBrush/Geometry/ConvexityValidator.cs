using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Validates a brush: winds it, checks for degenerate/empty faces and
    /// that every wound vertex lies behind every plane (convexity).
    /// </summary>
    public static class ConvexityValidator
    {
        public static bool TryValidate(Brush brush, out List<BrushIssue> issues)
            => TryValidate(brush, out issues, out _);

        /// <summary>Validate and also return the wound polygons for reuse
        /// (avoids double-winding in DocumentValidator).</summary>
        public static bool TryValidate(
            Brush brush, out List<BrushIssue> issues, out List<FacePolygon> polygons)
        {
            issues = new List<BrushIssue>();
            List<FacePolygon> polys;
            try { polys = WindingCache.Wind(brush); }
            catch (System.Exception e)
            {
                polygons = null;
                issues.Add(new BrushIssue(EIssueSeverity.Error, null, "DEGENERATE", e.Message));
                return false;
            }
            polygons = polys;

            // Redundant planes (clipped away entirely) are harmless and arise
            // naturally from clip/intersect; only a polyhedron with fewer than
            // 4 bounding faces is degenerate.
            if (polys.Count < 4)
                issues.Add(new BrushIssue(EIssueSeverity.Error, null, "DEGENERATE",
                    $"Brush has {brush.Faces.Count} planes but only {polys.Count} valid faces."));

            foreach (var poly in polys)
                foreach (var other in brush.Faces)
                    foreach (var p in poly.Points)
                        if (other.Plane.SignedDistanceTo(p) > BrushEpsilon.Distance * 10f)
                        {
                            issues.Add(new BrushIssue(EIssueSeverity.Error, null, "NON_CONVEX",
                                "A face vertex lies outside another face plane (non-convex brush)."));
                            return false;
                        }

            return issues.Count == 0;
        }

        public static bool IsValid(Brush brush)
            => TryValidate(brush, out _);
    }
}
