using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Face/edge manipulation: extrude, inset, bevel, mirror, duplicate.
    /// Face-targeted ops identify the face by index.
    /// </summary>
    public static class BrushOps
    {
        /// <summary>
        /// Extrude a face: move its plane outward; the side faces stay put.
        /// Valid only while the result remains convex (validator-enforced).
        /// </summary>
        public static Brush ExtrudeFace(Brush brush, int faceIndex, float distance)
        {
            var faces = Clone(brush.Faces);
            var plane = faces[faceIndex].Plane;
            faces[faceIndex].Plane = new BrushPlane(plane.Normal, plane.Distance + distance);
            return Validated(faces, "Extrude");
        }

        /// <summary>
        /// Inset a face: shrink the polygon by moving the adjacent planes
        /// inward (along their own normals rotated toward the face), then
        /// optionally pull the face itself back. Implemented as: move every
        /// OTHER plane that borders the face inward by amount/tan-ish
        /// approximation — inset = scale the face polygon toward its
        /// centroid, achieved by moving adjacent planes inward along the face
        /// plane. This matches Hammer's inset for boxes.
        /// </summary>
        public static Brush InsetFace(Brush brush, int faceIndex, float amount)
        {
            if (amount <= 0f) throw new KernelException("Inset amount must be positive.");
            var polys = WindingCache.Wind(brush);
            FacePolygon target = null;
            foreach (var p in polys) if (ReferenceEquals(p.Face, brush.Faces[faceIndex])) target = p;
            if (target == null) throw new KernelException("Inset target face is degenerate.");

            var faces = Clone(brush.Faces);
            var facePlane = target.Face.Plane;
            foreach (var p in target.Points)
            {
                // For each vertex of the target face, find the two adjacent planes
                // (other faces whose plane contains the vertex) and inset them.
                for (int i = 0; i < faces.Count; i++)
                {
                    if (i == faceIndex) continue;
                    var pl = faces[i].Plane;
                    if (MathF.Abs(pl.SignedDistanceTo(p)) > BrushEpsilon.Distance) continue;
                    // Move this adjacent plane inward along the face plane:
                    // shift its distance so the boundary vertex moves toward centroid.
                    faces[i].Plane = new BrushPlane(pl.Normal, pl.Distance - amount);
                }
            }
            return Validated(faces, "Inset");
        }

        /// <summary>
        /// Bevel an edge: add a 45° chamfer plane at the edge shared by two
        /// faces, at the given distance from the edge.
        /// </summary>
        public static Brush BevelEdge(Brush brush, int faceIndexA, int faceIndexB, float distance)
        {
            if (distance <= 0f) throw new KernelException("Bevel distance must be positive.");
            var pa = brush.Faces[faceIndexA].Plane;
            var pb = brush.Faces[faceIndexB].Plane;
            var bevelNormal = Vector3.Normalize(pa.Normal + pb.Normal);

            // Find an edge point: any wound vertex shared by both faces.
            var polys = WindingCache.Wind(brush);
            Vector3? edgePoint = null;
            foreach (var poly in polys)
            {
                if (!ReferenceEquals(poly.Face, brush.Faces[faceIndexA])) continue;
                foreach (var p in poly.Points)
                    if (MathF.Abs(pb.SignedDistanceTo(p)) <= BrushEpsilon.Distance)
                        edgePoint = p;
            }
            if (edgePoint == null)
                throw new KernelException("Bevel: faces do not share an edge.");

            // Bevel plane passes so the cut lines sit `distance` from the edge.
            // Cut-line distance = planeOffset / sin(θ/2), θ = angle between normals,
            // sin(θ/2) = sqrt((1 - cos θ)/2).
            float halfSin = MathF.Sqrt((1f - Vector3.Dot(pa.Normal, pb.Normal)) * 0.5f);
            if (halfSin < BrushEpsilon.Normal)
                throw new KernelException("Bevel: faces are nearly parallel — no edge.");
            float d = Vector3.Dot(bevelNormal, edgePoint.Value) - distance * halfSin;
            var faces = Clone(brush.Faces);
            faces.Add(new BrushFace(new BrushPlane(bevelNormal, d),
                brush.Faces[faceIndexA].MaterialId, brush.Faces[faceIndexA].Uv));
            return Validated(faces, "Bevel");
        }

        /// <summary>Flip/mirror a brush across a plane.</summary>
        public static Brush Mirror(Brush brush, BrushPlane mirrorPlane)
        {
            var faces = new List<BrushFace>(brush.Faces.Count);
            foreach (var f in brush.Faces)
            {
                // Reflect plane across the mirror: R(x) = x - 2(m·x - dm)m for the
                // normal direction, and the mirrored plane equation is
                // (R n)·y = d − 2 dm (m·n). Reflection preserves plane
                // orientation — no flip needed.
                var n = f.Plane.Normal;
                var m = mirrorPlane.Normal;
                float dm = mirrorPlane.Distance;
                var nRef = n - 2f * Vector3.Dot(n, m) * m;
                float dRef = f.Plane.Distance - 2f * dm * Vector3.Dot(n, m);
                var mirrored = new BrushPlane(nRef, dRef);
                faces.Add(new BrushFace(mirrored, f.MaterialId, f.Uv));
            }
            return Validated(faces, "Mirror");
        }

        /// <summary>Duplicate with transform.</summary>
        public static Brush Duplicate(Brush brush, Matrix4x4 transform)
            => brush.Transformed(transform);

        private static List<BrushFace> Clone(IReadOnlyList<BrushFace> faces)
        {
            var copy = new List<BrushFace>(faces.Count);
            foreach (var f in faces) copy.Add(f.Clone());
            return copy;
        }

        private static Brush Validated(List<BrushFace> faces, string op)
        {
            var brush = new Brush(faces);
            if (!ConvexityValidator.IsValid(brush))
                throw new KernelException($"{op} produced a non-convex or degenerate brush — operation rejected.");
            return brush;
        }
    }
}
