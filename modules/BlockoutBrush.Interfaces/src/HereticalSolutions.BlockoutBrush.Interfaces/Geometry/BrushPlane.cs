using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Outward-facing plane of a convex brush: Normal . X = Distance.
    /// </summary>
    public readonly struct BrushPlane
    {
        public readonly Vector3 Normal;
        public readonly float Distance;

        public BrushPlane(Vector3 normal, float distance)
        {
            Normal = Vector3.Normalize(normal);
            Distance = distance;
        }

        public float SignedDistanceTo(Vector3 point)
            => Vector3.Dot(Normal, point) - Distance;

        public Vector3 Project(Vector3 point)
            => point - Normal * SignedDistanceTo(point);

        public BrushPlane Flipped() => new BrushPlane(-Normal, -Distance);

        /// <summary>Orthonormal basis spanning the plane (u,v), stable per normal.</summary>
        public void ComputeBasis(out Vector3 u, out Vector3 v)
        {
            var refAxis = System.MathF.Abs(Normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            u = Vector3.Normalize(Vector3.Cross(refAxis, Normal));
            v = Vector3.Cross(Normal, u);
        }

        /// <summary>Plane from three points (CCW seen from outside, .map convention).</summary>
        public static BrushPlane FromPoints(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            return new BrushPlane(n, Vector3.Dot(n, a));
        }
    }
}
