using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// A convex polyhedron defined by planes. Convexity is structural: all
    /// edits re-solve the brush from its planes and reject non-convex
    /// results (see ConvexityValidator).
    /// </summary>
    public sealed class Brush
    {
        private readonly List<BrushFace> _faces;
        public IReadOnlyList<BrushFace> Faces => _faces;

        public Brush(IEnumerable<BrushFace> faces)
        {
            _faces = new List<BrushFace>(faces ?? throw new ArgumentNullException(nameof(faces)));
            if (_faces.Count < 4)
                throw new KernelException("A brush needs at least 4 faces (planes).");
        }

        public Brush Clone()
        {
            var copy = new List<BrushFace>(_faces.Count);
            foreach (var f in _faces) copy.Add(f.Clone());
            return new Brush(copy);
        }

        public Brush Transformed(Matrix4x4 transform)
        {
            if (!Matrix4x4.Invert(transform, out var inv))
                throw new KernelException("Non-invertible brush transform.");
            var invT = Matrix4x4.Transpose(inv);
            var copy = new List<BrushFace>(_faces.Count);
            foreach (var f in _faces)
            {
                // Plane transform: n' = normalize(invT * n); d' from transformed point.
                var n4 = Vector4.Transform(new Vector4(f.Plane.Normal, 0f), invT);
                var n = Vector3.Normalize(new Vector3(n4.X, n4.Y, n4.Z));
                var p = Vector3.Transform(f.Plane.Normal * f.Plane.Distance, transform);
                copy.Add(new BrushFace(new BrushPlane(n, Vector3.Dot(n, p)), f.MaterialId, f.Uv));
            }
            return new Brush(copy);
        }
    }

    public class KernelException : Exception
    {
        public KernelException(string message) : base(message) { }
    }
}
