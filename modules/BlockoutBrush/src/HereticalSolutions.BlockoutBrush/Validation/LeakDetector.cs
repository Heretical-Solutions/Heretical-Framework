using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Pointfile-style leak detection. Engine-free voxel
    /// flood fill:
    /// 1. Sealing brushes (Sealing &amp;&amp; effectively Visible) fill the voxels
    ///    whose centers lie inside them (point-in-convex-polyhedron: behind
    ///    all planes within BrushEpsilon.Distance).
    /// 2. From each LeakOriginNode a 6-connected BFS walks non-solid cells
    ///    inside the document AABB inflated by one cell.
    /// 3. Reaching the inflated boundary shell = leak; the walked path is
    ///    stored on the node's LastLeakPath for pointfile drawing.
    ///
    /// Complexity guard: the voxel count is capped (4M); when exceeded the
    /// grid is coarsened and a warning issued. Cell size is the current grid
    /// size clamped to a minimum of 0.25.
    /// </summary>
    public static class LeakDetector
    {
        public const int MaxVoxels = 4_000_000;
        public const float MinCellSize = 0.25f;

        public sealed class LeakCheckResult
        {
            public readonly List<BrushIssue> Issues = new List<BrushIssue>();
            public float CellSize;
            public int VoxelCount;
            /// <summary>True when the voxel cap forced a coarser grid.</summary>
            public bool Coarsened;
        }

        /// <summary>Runs the leak check. grid may be null (cell = 1.0).</summary>
        public static LeakCheckResult Check(BrushDocument document, GridSettings grid = null)
        {
            var result = new LeakCheckResult();

            // Collect sealing brushes, leak origins, and the document AABB.
            var sealing = new List<Brush>();
            var origins = new List<LeakOriginNode>();
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var node in document.AllNodes())
            {
                switch (node)
                {
                    case BrushNode bn when bn.Brush != null && bn.Sealing && IsEffectivelyVisible(bn):
                        sealing.Add(bn.Brush);
                        var bounds = Measurement.Measure(bn.Brush);
                        min = Vector3.Min(min, bounds.Min);
                        max = Vector3.Max(max, bounds.Max);
                        break;
                    case LeakOriginNode origin:
                        origins.Add(origin);
                        break;
                }
            }

            if (origins.Count == 0)
            {
                result.Issues.Add(new BrushIssue(EIssueSeverity.Info, string.Empty,
                    "LEAK_NO_ORIGIN", "No leak origin markers in the document."));
                return result;
            }
            if (sealing.Count == 0)
            {
                foreach (var origin in origins)
                    ReportLeak(result, origin, new List<Vector3> { origin.Position },
                        "No sealing brushes; the origin is in the void.");
                return result;
            }

            // Grid over the document AABB, inflated by one cell per side.
            float cell = MathF.Max(grid?.Size ?? 1f, MinCellSize);
            int nx, ny, nz;
            long voxels;
            while (true)
            {
                var size = max - min;
                nx = (int)MathF.Ceiling(size.X / cell) + 2;
                ny = (int)MathF.Ceiling(size.Y / cell) + 2;
                nz = (int)MathF.Ceiling(size.Z / cell) + 2;
                voxels = (long)nx * ny * nz;
                if (voxels <= MaxVoxels || cell >= 1024f)
                    break;
                cell *= 2f;
                result.Coarsened = true;
            }
            // Hard guard: if the grid is still over the cap at the coarsening
            // ceiling, refuse instead of attempting an overflowing allocation.
            if (voxels > MaxVoxels)
            {
                result.Issues.Add(new BrushIssue(EIssueSeverity.Warning, string.Empty,
                    "LEAK_TOO_LARGE",
                    $"Document is too large to flood-fill even at cell {cell:0.###} " +
                    $"({voxels} voxels > cap {MaxVoxels}). Split the level or raise the cap deliberately."));
                return result;
            }
            result.CellSize = cell;
            result.VoxelCount = (int)voxels;

            var origin0 = min - new Vector3(cell); // index (0,0,0) center
            if (result.Coarsened)
            {
                result.Issues.Add(new BrushIssue(EIssueSeverity.Warning, string.Empty,
                    "LEAK_COARSE", $"Voxel cap ({MaxVoxels}) exceeded; coarsened grid to cell {cell:0.###}."));
            }

            // Solid mask: cell center inside any sealing brush.
            var solid = new bool[nx * ny * nz];
            for (int iz = 0; iz < nz; iz++)
            {
                float cz = origin0.Z + iz * cell;
                for (int iy = 0; iy < ny; iy++)
                {
                    float cy = origin0.Y + iy * cell;
                    for (int ix = 0; ix < nx; ix++)
                    {
                        var center = new Vector3(origin0.X + ix * cell, cy, cz);
                        foreach (var brush in sealing)
                        {
                            if (Contains(brush, center))
                            {
                                solid[ix + nx * (iy + ny * iz)] = true;
                                break;
                            }
                        }
                    }
                }
            }

            // BFS per origin. The neighbour offsets are loop-invariant:
            // allocate them once per check instead of per visited cell
            // (stackalloc inside the BFS loop would accumulate stack use).
            Span<int> dx = stackalloc int[] { 1, -1, 0, 0, 0, 0 };
            Span<int> dy = stackalloc int[] { 0, 0, 1, -1, 0, 0 };
            Span<int> dz = stackalloc int[] { 0, 0, 0, 0, 1, -1 };
            var visited = new bool[nx * ny * nz];
            var parents = new int[nx * ny * nz];
            var queue = new Queue<int>();
            foreach (var origin in origins)
            {
                Array.Clear(visited, 0, visited.Length);
                Array.Clear(parents, 0, parents.Length);
                queue.Clear();

                int sx = (int)MathF.Floor((origin.Position.X - origin0.X) / cell);
                int sy = (int)MathF.Floor((origin.Position.Y - origin0.Y) / cell);
                int sz = (int)MathF.Floor((origin.Position.Z - origin0.Z) / cell);

                int start;
                if (sx < 0 || sx >= nx || sy < 0 || sy >= ny || sz < 0 || sz >= nz)
                {
                    result.Issues.Add(new BrushIssue(EIssueSeverity.Warning, origin.Id,
                        "LEAK_ORIGIN_OUTSIDE", "Leak origin is outside the document bounds."));
                    origin.LastLeakPath.Clear();
                    continue;
                }
                start = sx + nx * (sy + ny * sz);
                if (solid[start])
                {
                    result.Issues.Add(new BrushIssue(EIssueSeverity.Warning, origin.Id,
                        "LEAK_ORIGIN_IN_SOLID", "Leak origin sits inside a solid brush."));
                    origin.LastLeakPath.Clear();
                    continue;
                }

                visited[start] = true;
                parents[start] = -1;
                queue.Enqueue(start);

                bool leaked = false;
                int end = -1;
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    int cx = cur % nx;
                    int cy = (cur / nx) % ny;
                    int cz = cur / (nx * ny);

                    if (cx == 0 || cx == nx - 1 || cy == 0 || cy == ny - 1 || cz == 0 || cz == nz - 1)
                    {
                        leaked = true;
                        end = cur;
                        break;
                    }

                    // 6-connected neighbours.
                    for (int i = 0; i < 6; i++)
                    {
                        int ex = cx + dx[i], ey = cy + dy[i], ez = cz + dz[i];
                        int next = ex + nx * (ey + ny * ez);
                        if (visited[next] || solid[next])
                            continue;
                        visited[next] = true;
                        parents[next] = cur;
                        queue.Enqueue(next);
                    }
                }

                if (leaked)
                {
                    // Reconstruct the path origin -> boundary (pointfile).
                    var cells = new List<Vector3>();
                    for (int at = end; at >= 0; at = parents[at])
                    {
                        int cx = at % nx;
                        int cy = (at / nx) % ny;
                        int cz = at / (nx * ny);
                        cells.Add(new Vector3(
                            origin0.X + cx * cell,
                            origin0.Y + cy * cell,
                            origin0.Z + cz * cell));
                    }
                    cells.Reverse();
                    var path = new List<Vector3>(cells.Count + 1) { origin.Position };
                    path.AddRange(cells);
                    ReportLeak(result, origin, path,
                        $"Leak to the void ({path.Count} points, cell {cell:0.###}).");
                }
                else
                {
                    origin.LastLeakPath.Clear();
                }
            }
            return result;
        }

        private static void ReportLeak(LeakCheckResult result, LeakOriginNode origin,
            List<Vector3> path, string message)
        {
            origin.LastLeakPath.Clear();
            origin.LastLeakPath.AddRange(path);
            result.Issues.Add(new BrushIssue(EIssueSeverity.Error, origin.Id, "LEAK", message));
        }

        /// <summary>Point-in-convex-polyhedron: behind all planes.</summary>
        public static bool Contains(Brush brush, Vector3 point)
        {
            foreach (var face in brush.Faces)
                if (face.Plane.SignedDistanceTo(point) > BrushEpsilon.Distance)
                    return false;
            return true;
        }

        /// <summary>Visibility of a node and all ancestor groups.</summary>
        public static bool IsEffectivelyVisible(DocumentNode node)
        {
            for (var at = node; at != null; at = at.Parent)
                if (!at.Visible)
                    return false;
            return true;
        }

        /// <summary>Lock state of a node and all ancestor groups.</summary>
        public static bool IsEffectivelyLocked(DocumentNode node)
        {
            for (var at = node; at != null; at = at.Parent)
                if (at.Locked)
                    return true;
            return false;
        }
    }
}
