using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Wound (ordered, convex) polygon of a brush face.</summary>
    public sealed class FacePolygon
    {
        public readonly BrushFace Face;
        public readonly List<Vector3> Points;

        public FacePolygon(BrushFace face, List<Vector3> points)
        {
            Face = face;
            Points = points;
        }
    }
}
