using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// BSP-style CSG over plane-based convex brushes (TrenchBroom/SabreCSG
    /// lineage). Engine-free, preserves planes and texture axes. Default
    /// backend.
    ///
    /// Implementation note: operands are decomposed via half-space clipping
    /// (each intermediate piece = current remainder ∩ one operand plane).
    /// This yields non-overlapping convex pieces by construction. Coplanar-
    /// face merging / dedup hardening is not implemented (known limitation).
    /// </summary>
    public sealed class BspCsgBackend : ICsgBackend
    {
        public ECsgBackendId Id => ECsgBackendId.Bsp;
        public string DisplayName => "BSP (built-in)";
        public bool IsAvailable => true;

        public IReadOnlyList<Brush> Execute(
            ECsgOperation operation, Brush subject, Brush operand, float hollowThickness = 0f)
        {
            switch (operation)
            {
                case ECsgOperation.Merge:     return Merge(subject, operand);
                case ECsgOperation.Intersect: return Intersect(subject, operand);
                case ECsgOperation.Subtract:  return Subtract(subject, operand);
                case ECsgOperation.Hollow:    return Hollow(subject, hollowThickness);
                default: throw new KernelException("Unknown CSG operation.");
            }
        }

        /// <summary>A ∪ B as a non-overlapping piece list: A plus the pieces of B outside A.</summary>
        public static IReadOnlyList<Brush> Merge(Brush a, Brush b)
        {
            var result = new List<Brush> { a.Clone() };
            result.AddRange(Subtract(b, a));
            return result;
        }

        /// <summary>A ∩ B: all planes of both (result is convex).</summary>
        public static IReadOnlyList<Brush> Intersect(Brush subject, Brush operand)
        {
            var faces = new List<BrushFace>(subject.Faces.Count + operand.Faces.Count);
            foreach (var f in subject.Faces) faces.Add(f.Clone());
            foreach (var f in operand.Faces) faces.Add(f.Clone());
            var result = new List<Brush>(1);
            var candidate = new Brush(faces);
            if (ConvexityValidator.IsValid(candidate)) result.Add(candidate);
            return result;
        }

        /// <summary>
        /// A − B as a non-overlapping convex piece list, by sequential
        /// half-space clipping:
        ///   pieces ← { A ∩ ¬pᵢ } for each operand plane i
        ///   remainder ← A ∩ p₁ ∩ … ∩ pᵢ (carried between iterations)
        /// The union of pieces is exactly A − B and pieces never overlap.
        /// </summary>
        public static IReadOnlyList<Brush> Subtract(Brush subject, Brush operand)
        {
            var pieces = new List<Brush>();
            Brush remainder = subject.Clone();

            foreach (var opFace in operand.Faces)
            {
                // Piece outside this plane (and inside all previous ones).
                var outsideFaces = CloneFaces(remainder.Faces);
                outsideFaces.Add(new BrushFace(opFace.Plane.Flipped(),
                    remainder.Faces[0].MaterialId, remainder.Faces[0].Uv));
                var outside = TryMake(outsideFaces);
                if (outside != null) pieces.Add(outside);

                // Remainder: clip to the inside of this plane.
                var insideFaces = CloneFaces(remainder.Faces);
                insideFaces.Add(new BrushFace(opFace.Plane,
                    remainder.Faces[0].MaterialId, remainder.Faces[0].Uv));
                remainder = TryMake(insideFaces);
                if (remainder == null) break; // fully carved away
            }
            return pieces;
        }

        /// <summary>
        /// Hollow: shrink all planes inward by thickness to form the inner
        /// cavity brush, then subtract it (a shell is not convex, so the
        /// result is a piece list).
        /// </summary>
        public static IReadOnlyList<Brush> Hollow(Brush brush, float thickness)
        {
            if (thickness <= 0f) throw new KernelException("Hollow thickness must be positive.");
            var innerFaces = new List<BrushFace>(brush.Faces.Count);
            foreach (var f in brush.Faces)
                innerFaces.Add(new BrushFace(
                    new BrushPlane(f.Plane.Normal, f.Plane.Distance - thickness),
                    f.MaterialId, f.Uv));
            var inner = new Brush(innerFaces);
            if (!ConvexityValidator.IsValid(inner))
                throw new KernelException("Hollow thickness too large: inner brush collapsed.");
            return Subtract(brush, inner);
        }

        private static List<BrushFace> CloneFaces(IReadOnlyList<BrushFace> faces)
        {
            var copy = new List<BrushFace>(faces.Count);
            foreach (var f in faces) copy.Add(f.Clone());
            return copy;
        }

        private static Brush TryMake(List<BrushFace> faces)
        {
            var candidate = new Brush(faces);
            return ConvexityValidator.IsValid(candidate) ? candidate : null;
        }
    }
}
