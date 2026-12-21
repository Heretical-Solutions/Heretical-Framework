using System;
using System.Collections.Generic;
using System.Numerics;
using ManifoldNET;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Manifold-backed CSG (ManifoldNET 1.0.7-alpha, Apache-2.0, native C++
    /// via C# bindings). Opt-in backend selected via the editor UI toggle;
    /// BSP remains the default.
    ///
    /// Native pairing: the binding is written against the manifold source at
    /// ManifoldNET's build commit (upstream manifold 2.5.x). Building a
    /// *newer* manifold (3.x) makes even Manifold.Cube return
    /// InvalidConstruction, so a native must be built from that exact commit
    /// (serial, no TBB).
    ///
    /// Pipeline: brush planes -> wound polygons -> welded triangle MeshGL ->
    /// Manifold booleans -> recursive half-space convex decomposition ->
    /// convex brush set. The output re-extracts face planes from the result
    /// mesh, so texture axes are not carried through (new faces get the
    /// subject's first-face material/UV, as with the BSP backend).
    ///
    /// Note on decomposition: Manifold.Decompose() splits *surface* connected
    /// components — for a hollow result it returns the outer surface (positive
    /// volume) and the cavity surface (negative volume) separately — so it
    /// cannot by itself yield convex solids. We instead recursively split the
    /// result by its own face planes via SplitByPlane until each piece extracts
    /// as a convex brush (an arrangement of half-spaces). This handles convex,
    /// non-convex, hollow and disconnected results uniformly.
    /// </summary>
    public sealed class ManifoldCsgBackend : ICsgBackend
    {
        public ECsgBackendId Id => ECsgBackendId.Manifold;
        public string DisplayName => "Manifold (native)";

        // Weld tolerance for the triangle MeshGL: wound faces compute shared
        // corners independently, so identical points can differ by a few ULPs
        // at blockout scale.
        private const float WeldEpsilon = 1e-3f;

        // Triangle planes within this normal cone / distance band are the same
        // face. Kept tight enough not to merge a bevel into its neighbours.
        private const float PlaneNormalTolerance = 0.9999f;
        private const float PlaneDistanceTolerance = 1e-3f;

        private const float VolumeTolerance = 0.01f;   // 1% brush-vs-manifold agreement
        private const int MaxSplitDepth = 48;
        private const int MaxPieces = 512;

        private bool? _available;

        /// <summary>
        /// Real native probe: construct and tear down a unit cube through the
        /// ManifoldNET P/Invoke layer. A missing/incompatible libmanifoldc
        /// throws (DllNotFound / EntryPointNotFound / non-NoError status).
        /// </summary>
        public bool IsAvailable
        {
            get
            {
                if (_available.HasValue) return _available.Value;
                try
                {
                    using var probe = Manifold.Cube(1f, 1f, 1f, true);
                    _available = !probe.IsEmpty && probe.Status == ManifoldError.NoError;
                }
                catch (Exception)
                {
                    _available = false;
                }
                return _available.Value;
            }
        }

        public IReadOnlyList<Brush> Execute(
            ECsgOperation operation, Brush subject, Brush operand, float hollowThickness = 0f)
        {
            switch (operation)
            {
                case ECsgOperation.Merge:     return Boolean(subject, operand, BoolOperationType.Add);
                case ECsgOperation.Intersect: return Boolean(subject, operand, BoolOperationType.Intersect);
                case ECsgOperation.Subtract:  return Boolean(subject, operand, BoolOperationType.Subtract);
                case ECsgOperation.Hollow:    return Hollow(subject, hollowThickness);
                default: throw new KernelException("Unknown CSG operation.");
            }
        }

        private IReadOnlyList<Brush> Boolean(Brush subject, Brush operand, BoolOperationType op)
        {
            if (subject == null) throw new KernelException("Manifold CSG needs a subject brush.");
            if (operand == null) throw new KernelException("Manifold CSG needs an operand brush.");

            using var a = ToManifold(subject);
            using var b = ToManifold(operand);
            using var result = Manifold.BooleanOperation(a, b, op);
            if (result.Status != ManifoldError.NoError)
                throw new KernelException($"Manifold boolean failed: {result.Status}.");
            return ToBrushes(result, subject);
        }

        private IReadOnlyList<Brush> Hollow(Brush brush, float thickness)
        {
            if (thickness <= 0f) throw new KernelException("Hollow thickness must be positive.");

            var innerFaces = new List<BrushFace>(brush.Faces.Count);
            foreach (var f in brush.Faces)
                innerFaces.Add(new BrushFace(
                    new BrushPlane(f.Plane.Normal, f.Plane.Distance - thickness),
                    f.MaterialId, f.Uv));

            Brush inner;
            try { inner = new Brush(innerFaces); }
            catch (KernelException)
            {
                throw new KernelException("Hollow thickness too large: inner brush collapsed.");
            }
            if (!ConvexityValidator.IsValid(inner))
                throw new KernelException("Hollow thickness too large: inner brush collapsed.");

            using var outerM = ToManifold(brush);
            using var innerM = ToManifold(inner);
            using var result = Manifold.Difference(outerM, innerM);
            if (result.Status != ManifoldError.NoError)
                throw new KernelException($"Manifold hollow failed: {result.Status}.");
            return ToBrushes(result, brush);
        }

        // ------------------------------------------------------------------
        // Brush -> Manifold
        // ------------------------------------------------------------------

        private static Manifold ToManifold(Brush brush)
        {
            var polys = WindingSolver.Wind(brush);
            var welder = new VertexWelder(WeldEpsilon);
            var tris = new List<uint>(polys.Count * 6);

            foreach (var poly in polys)
            {
                var pts = poly.Points;
                if (pts.Count < 3) continue;
                var faceNormal = poly.Face.Plane.Normal;

                int n = pts.Count;
                var idx = new int[n];
                for (int i = 0; i < n; i++)
                {
                    idx[i] = welder.Add(pts[i]);
                    welder.AccumulateNormal(idx[i], faceNormal);
                }

                // Convex face: fan triangulation, CCW from outside.
                for (int i = 1; i < n - 1; i++)
                {
                    tris.Add((uint)idx[0]);
                    tris.Add((uint)idx[i]);
                    tris.Add((uint)idx[i + 1]);
                }
            }

            if (tris.Count < 12)
                throw new KernelException("Brush produced no manifold mesh (degenerate faces).");

            welder.Build(out var positions, out var normals);
            int vertexCount = positions.Count;

            // MeshGL vertex properties: position (3) + normal (3).
            var props = new float[vertexCount * 6];
            for (int i = 0; i < vertexCount; i++)
            {
                var p = positions[i];
                var nn = normals[i];
                nn = nn.LengthSquared() > 1e-12f ? Vector3.Normalize(nn) : Vector3.UnitY;
                props[i * 6] = p.X;     props[i * 6 + 1] = p.Y;     props[i * 6 + 2] = p.Z;
                props[i * 6 + 3] = nn.X; props[i * 6 + 4] = nn.Y;  props[i * 6 + 5] = nn.Z;
            }

            using var mesh = new MeshGL(props, tris.ToArray(), 6);
            var manifold = Manifold.Create(mesh);
            if (manifold.Status != ManifoldError.NoError || manifold.IsEmpty)
            {
                manifold.Dispose();
                throw new KernelException(
                    "Manifold could not build a manifold from the brush mesh " +
                    $"(status: {manifold.Status}). The brush may be non-manifold or degenerate.");
            }
            return manifold;
        }

        // ------------------------------------------------------------------
        // Manifold -> convex brush set
        // ------------------------------------------------------------------

        private static IReadOnlyList<Brush> ToBrushes(Manifold manifold, Brush template)
        {
            string material = template.Faces.Count > 0 ? template.Faces[0].MaterialId : "dev/grid_default";
            var uv = template.Faces.Count > 0 ? template.Faces[0].Uv : UvAxes.Default;

            var result = new List<Brush>();
            if (manifold.IsEmpty || manifold.TriangleNumber == 0) return result;

            int nodes = 0;
            DecomposeConvex(manifold, 0, material, uv, result, ref nodes);
            return result;
        }

        /// <summary>
        /// If the solid is a single convex cell, extract its faces and build a
        /// brush; otherwise split it by one of its face planes and recurse.
        /// An arrangement of half-space planes always terminates in convex
        /// cells; the depth/node caps guard pathological input.
        /// </summary>
        private static void DecomposeConvex(
            Manifold manifold, int depth, string material, UvAxes uv,
            List<Brush> result, ref int nodes)
        {
            if (manifold.IsEmpty || manifold.TriangleNumber < 4) return;
            if (result.Count >= MaxPieces) return;

            if (TryExtractConvex(manifold, material, uv, out var brush))
            {
                result.Add(brush);
                return;
            }
            if (depth >= MaxSplitDepth) return;

            var candidates = CollectCandidatePlanes(manifold);
            foreach (var plane in candidates)
            {
                if (++nodes > MaxPieces * 64) return;
                var n = new Vector3(plane.X, plane.Y, plane.Z);
                var (front, back) = manifold.SplitByPlane(n.X, n.Y, n.Z, plane.W);

                bool usable =
                    !front.IsEmpty && !back.IsEmpty &&
                    MathF.Abs(front.Properties.volume) > 1e-6f &&
                    MathF.Abs(back.Properties.volume) > 1e-6f;
                if (!usable)
                {
                    front.Dispose();
                    back.Dispose();
                    continue;
                }

                DecomposeConvex(front, depth + 1, material, uv, result, ref nodes);
                DecomposeConvex(back, depth + 1, material, uv, result, ref nodes);
                front.Dispose();
                back.Dispose();
                return;
            }
        }

        /// <summary>
        /// Rebuild the brush for a convex solid: group the result triangles by
        /// plane, resolve outward orientation against the component centroid
        /// (raw winding is not trusted), refit each plane distance as the
        /// max-projection support distance over that plane's own vertices, then
        /// accept only if the reconstructed brush validates *and* its volume
        /// matches the source solid.
        /// </summary>
        private static bool TryExtractConvex(
            Manifold manifold, string material, UvAxes uv, out Brush brush)
        {
            brush = null;

            var mesh = manifold.MeshGL;
            int numProp = mesh.PropertiesNumber;
            if (numProp < 3) return false;
            var vp = mesh.VerticesProperties;
            var tv = mesh.TriangleVertices;
            int triCount = mesh.TriangleNumber;
            if (triCount < 4 || vp == null || tv == null) return false;

            // Component centroid (inside for a convex cell).
            var centroid = Vector3.Zero;
            for (int i = 0; i < tv.Length; i++)
                centroid += ReadPosition(vp, numProp, (int)tv[i]);
            centroid /= tv.Length;

            // Raw oriented triangle planes.
            var normals = new List<Vector3>(triCount);
            var offsets = new List<float>(triCount);
            var triA = new List<int>(triCount);
            var triB = new List<int>(triCount);
            var triC = new List<int>(triCount);

            for (int t = 0; t < triCount; t++)
            {
                int ia = (int)tv[t * 3], ib = (int)tv[t * 3 + 1], ic = (int)tv[t * 3 + 2];
                var a = ReadPosition(vp, numProp, ia);
                var b = ReadPosition(vp, numProp, ib);
                var c = ReadPosition(vp, numProp, ic);
                var n = Vector3.Cross(b - a, c - a);
                if (n.LengthSquared() < 1e-16f) continue;
                n = Vector3.Normalize(n);
                float d = Vector3.Dot(n, a);
                if (Vector3.Dot(n, centroid) - d > 0f) { n = -n; d = -d; } // point outward

                normals.Add(n); offsets.Add(d);
                triA.Add(ia); triB.Add(ib); triC.Add(ic);
            }
            if (normals.Count < 4) return false;

            // Cluster coplanar triangles.
            var cluster = new int[normals.Count];
            for (int i = 0; i < cluster.Length; i++) cluster[i] = -1;

            var planes = new List<BrushPlane>();
            for (int i = 0; i < normals.Count; i++)
            {
                if (cluster[i] >= 0) continue;
                int id = planes.Count;
                var nAcc = Vector3.Zero;
                for (int j = i; j < normals.Count; j++)
                {
                    if (cluster[j] >= 0) continue;
                    if (Vector3.Dot(normals[i], normals[j]) < PlaneNormalTolerance) continue;
                    if (MathF.Abs(offsets[i] - offsets[j]) > PlaneDistanceTolerance) continue;
                    cluster[j] = id;
                    nAcc += normals[j];
                }

                var n = nAcc.LengthSquared() > 1e-12f ? Vector3.Normalize(nAcc) : normals[i];

                // Support distance over this plane's own vertices only — using
                // all vertices would let a wrongly-oriented interior plane snap
                // onto an outer face.
                float d = float.MinValue;
                for (int j = 0; j < cluster.Length; j++)
                {
                    if (cluster[j] != id) continue;
                    d = MathF.Max(d, Vector3.Dot(n, ReadPosition(vp, numProp, triA[j])));
                    d = MathF.Max(d, Vector3.Dot(n, ReadPosition(vp, numProp, triB[j])));
                    d = MathF.Max(d, Vector3.Dot(n, ReadPosition(vp, numProp, triC[j])));
                }
                planes.Add(new BrushPlane(n, d));
            }
            if (planes.Count < 4) return false;

            // Convexity: every vertex behind every plane.
            float scale = 1f;
            for (int i = 0; i < tv.Length; i++)
                scale = MathF.Max(scale, ReadPosition(vp, numProp, (int)tv[i]).Length());
            float tol = MathF.Max(BrushEpsilon.Distance, scale * 1e-5f);

            for (int i = 0; i < tv.Length; i++)
            {
                var p = ReadPosition(vp, numProp, (int)tv[i]);
                for (int j = 0; j < planes.Count; j++)
                    if (planes[j].SignedDistanceTo(p) > tol) return false;
            }

            var faces = new List<BrushFace>(planes.Count);
            foreach (var plane in planes) faces.Add(new BrushFace(plane, material, uv));

            var candidate = BrushFactory.TryCreate(faces);
            if (candidate == null) return false;

            // Volume guard: the extracted brush must match the source solid.
            float sourceVolume = manifold.Properties.volume;
            if (sourceVolume <= 0f) return false;
            float brushVolume = Measurement.Volume(candidate);
            if (brushVolume <= 0f) return false;
            if (MathF.Abs(brushVolume - sourceVolume) >
                MathF.Max(1e-3f, VolumeTolerance * sourceVolume)) return false;

            brush = candidate;
            return true;
        }

        private static List<Vector4> CollectCandidatePlanes(Manifold manifold)
        {
            var mesh = manifold.MeshGL;
            int numProp = mesh.PropertiesNumber;
            if (numProp < 3) return new List<Vector4>();
            var vp = mesh.VerticesProperties;
            var tv = mesh.TriangleVertices;
            var result = new List<Vector4>();

            for (int t = 0; t < mesh.TriangleNumber; t++)
            {
                var a = ReadPosition(vp, numProp, (int)tv[t * 3]);
                var b = ReadPosition(vp, numProp, (int)tv[t * 3 + 1]);
                var c = ReadPosition(vp, numProp, (int)tv[t * 3 + 2]);
                var n = Vector3.Cross(b - a, c - a);
                if (n.LengthSquared() < 1e-16f) continue;
                n = Vector3.Normalize(n);
                float d = Vector3.Dot(n, a);

                bool duplicate = false;
                foreach (var p in result)
                {
                    var pn = new Vector3(p.X, p.Y, p.Z);
                    if (Vector3.Dot(pn, n) > PlaneNormalTolerance &&
                        MathF.Abs(p.W - d) <= PlaneDistanceTolerance)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (!duplicate) result.Add(new Vector4(n, d));
            }
            return result;
        }

        private static Vector3 ReadPosition(float[] vp, int numProp, int index)
            => new Vector3(vp[index * numProp], vp[index * numProp + 1], vp[index * numProp + 2]);

        /// <summary>
        /// Position-welding vertex pool for MeshGL. Shared brush corners are
        /// computed independently per face, so nearby points are merged by a
        /// quantised-grid lookup with a 27-cell neighbourhood scan.
        /// </summary>
        private sealed class VertexWelder
        {
            private readonly float _eps;
            private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();

            public VertexWelder(float eps) { _eps = eps; }

            public int Add(Vector3 p)
            {
                long qx = (long)MathF.Round(p.X / _eps);
                long qy = (long)MathF.Round(p.Y / _eps);
                long qz = (long)MathF.Round(p.Z / _eps);

                for (long dx = -1; dx <= 1; dx++)
                for (long dy = -1; dy <= 1; dy++)
                for (long dz = -1; dz <= 1; dz++)
                {
                    if (!_cells.TryGetValue(Hash(qx + dx, qy + dy, qz + dz), out var list))
                        continue;
                    foreach (int i in list)
                        if (Vector3.DistanceSquared(_points[i], p) <= _eps * _eps)
                            return i;
                }

                int id = _points.Count;
                _points.Add(p);
                _normals.Add(Vector3.Zero);
                long key = Hash(qx, qy, qz);
                if (!_cells.TryGetValue(key, out var cell))
                {
                    cell = new List<int>();
                    _cells[key] = cell;
                }
                cell.Add(id);
                return id;
            }

            public void AccumulateNormal(int index, Vector3 normal) => _normals[index] += normal;

            public void Build(out List<Vector3> positions, out List<Vector3> normals)
            {
                positions = _points;
                normals = _normals;
            }

            private static long Hash(long x, long y, long z)
                => (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L);
        }
    }
}
