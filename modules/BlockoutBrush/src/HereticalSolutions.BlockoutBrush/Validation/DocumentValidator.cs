using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Document-level validation; leak detection is provided by LeakDetector.</summary>
    public static class DocumentValidator
    {
        public static List<BrushIssue> Validate(BrushDocument document, GridSettings grid = null)
        {
            var issues = new List<BrushIssue>();
            foreach (var node in document.AllNodes())
            {
                if (node is BrushNode bn)
                {
                    if (bn.Brush == null)
                    {
                        issues.Add(new BrushIssue(EIssueSeverity.Error, bn.Id, "NULL_BRUSH", "Brush node has no brush."));
                        continue;
                    }
                    ConvexityValidator.TryValidate(bn.Brush, out var kernelIssues, out var polys);
                    foreach (var i in kernelIssues) i.NodeId = bn.Id;
                    issues.AddRange(kernelIssues);

                    // Off-grid check reuses the polygons wound by the validator.
                    if (grid != null && polys != null)
                    {
                        // Tolerance scales with grid size (float32 snap error at
                        // large grid steps exceeds the kernel epsilon).
                        float tol = BrushEpsilon.Distance * grid.Size;
                        foreach (var poly in polys)
                        {
                            bool reported = false;
                            foreach (var p in poly.Points)
                            {
                                if (System.Math.Abs(p.X - grid.Snap(p.X)) > tol ||
                                    System.Math.Abs(p.Y - grid.Snap(p.Y)) > tol ||
                                    System.Math.Abs(p.Z - grid.Snap(p.Z)) > tol)
                                {
                                    issues.Add(new BrushIssue(EIssueSeverity.Warning, bn.Id,
                                        "OFF_GRID", $"Vertex ({p.X:F3}, {p.Y:F3}, {p.Z:F3}) is off the grid."));
                                    reported = true;
                                    break; // one warning per brush is enough
                                }
                            }
                            if (reported) break;
                        }
                    }
                }
            }
            return issues;
        }
    }
}
