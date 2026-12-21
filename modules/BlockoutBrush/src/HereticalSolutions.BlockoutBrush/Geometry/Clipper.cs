using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>2/3-point clip planes, keep front/back/both.</summary>
    public static class Clipper
    {
        /// <summary>Returns the resulting brush(es); empty if fully clipped away.</summary>
        public static IReadOnlyList<Brush> Clip(Brush brush, BrushPlane clipPlane, EKeepSide keep)
        {
            var front = new List<BrushFace>(brush.Faces.Count + 1);
            foreach (var f in brush.Faces) front.Add(f.Clone());
            front.Add(new BrushFace(clipPlane, brush.Faces[0].MaterialId, UvAxes.Default));

            var back = new List<BrushFace>(brush.Faces.Count + 1);
            foreach (var f in brush.Faces) back.Add(f.Clone());
            back.Add(new BrushFace(clipPlane.Flipped(), brush.Faces[0].MaterialId, UvAxes.Default));

            var results = new List<Brush>(2);
            if (keep == EKeepSide.Front || keep == EKeepSide.Both)
                TryAdd(results, front);
            if (keep == EKeepSide.Back || keep == EKeepSide.Both)
                TryAdd(results, back);
            return results;
        }

        public static BrushPlane PlaneFrom2Points(System.Numerics.Vector3 a, System.Numerics.Vector3 b,
            System.Numerics.Vector3 viewDirection)
        {
            // Third point: offset perpendicular to (b-a) in the view plane.
            var axis = System.Numerics.Vector3.Normalize(b - a);
            var third = b + System.Numerics.Vector3.Normalize(
                System.Numerics.Vector3.Cross(axis, viewDirection));
            return BrushPlane.FromPoints(a, b, third);
        }

        public static BrushPlane PlaneFrom3Points(System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c)
            => BrushPlane.FromPoints(a, b, c);

        private static void TryAdd(List<Brush> results, List<BrushFace> faces)
        {
            var candidate = new Brush(faces);
            if (ConvexityValidator.IsValid(candidate))
                results.Add(candidate);
        }
    }
}
