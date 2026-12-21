using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Plane-set primitive generators. Stair and arch emit multiple
    /// convex brushes (a union command consumes them). Arch wedges are
    /// produced via partial-tube lathe parameters.
    /// </summary>
    public static class BrushFactory
    {
        private const string DefaultMaterial = "dev/grid_default";

        private static BrushFace F(Vector3 normal, float distance)
            => new BrushFace(new BrushPlane(normal, distance), DefaultMaterial, UvAxes.Default);

        public static Brush Box(Vector3 center, Vector3 extents, string material = DefaultMaterial)
        {
            var h = extents * 0.5f;
            return new Brush(new[]
            {
                new BrushFace(new BrushPlane(Vector3.UnitX,  center.X + h.X), material, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitX, -(center.X - h.X)), material, UvAxes.Default),
                new BrushFace(new BrushPlane(Vector3.UnitY,  center.Y + h.Y), material, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitY, -(center.Y - h.Y)), material, UvAxes.Default),
                new BrushFace(new BrushPlane(Vector3.UnitZ,  center.Z + h.Z), material, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitZ, -(center.Z - h.Z)), material, UvAxes.Default),
            });
        }

        /// <summary>Construct a brush only if it is valid; otherwise null. Used by importers.</summary>
        public static Brush TryCreate(System.Collections.Generic.IEnumerable<BrushFace> faces)
        {
            try
            {
                var brush = new Brush(faces);
                return ConvexityValidator.IsValid(brush) ? brush : null;
            }
            catch (KernelException) { return null; }
        }

        /// <summary>N-sided cylinder (prism with sides >= 3), axis along Y.</summary>
        public static Brush Cylinder(Vector3 center, float radius, float height, int sides, string material = DefaultMaterial)
        {
            if (sides < 3) throw new KernelException("Cylinder needs at least 3 sides.");
            var faces = new List<BrushFace>
            {
                new BrushFace(new BrushPlane(Vector3.UnitY, center.Y + height * 0.5f), material, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitY, -(center.Y - height * 0.5f)), material, UvAxes.Default),
            };
            for (int i = 0; i < sides; i++)
            {
                // Face normal at mid-angle of each segment for tangency.
                float mid = (i + 0.5f) * (MathF.PI * 2f / sides);
                var n = new Vector3(MathF.Cos(mid), 0, MathF.Sin(mid));
                float d = Vector3.Dot(n, center) + radius * MathF.Cos(MathF.PI / sides);
                faces.Add(new BrushFace(new BrushPlane(n, d), material, UvAxes.Default));
            }
            return new Brush(faces);
        }

        public static Brush Prism(Vector3 center, int sides, float radius, float height, string material = DefaultMaterial)
            => Cylinder(center, radius, height, sides, material);

        /// <summary>Wedge: box with the +X half sloped from top-back to bottom-front.</summary>
        public static Brush Wedge(Vector3 center, Vector3 extents, string material = DefaultMaterial)
        {
            var h = extents * 0.5f;
            // Slope plane through (center + (-hx, +hy, *)) and (center + (+hx, -hy, *)):
            // normal lies in the XY plane.
            var slopeNormal = Vector3.Normalize(new Vector3(h.Y, h.X, 0));
            var slopePoint = new Vector3(center.X - h.X, center.Y + h.Y, center.Z);
            float d = Vector3.Dot(slopeNormal, slopePoint);
            return new Brush(new[]
            {
                new BrushFace(new BrushPlane(-Vector3.UnitX, -(center.X - h.X)), material, UvAxes.Default),
                new BrushFace(new BrushPlane(Vector3.UnitY,  center.Y + h.Y), material, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitY, -(center.Y - h.Y)), material, UvAxes.Default),
                new BrushFace(new BrushPlane(Vector3.UnitZ,  center.Z + h.Z), material, UvAxes.Default),
                new BrushFace(new BrushPlane(-Vector3.UnitZ, -(center.Z - h.Z)), material, UvAxes.Default),
                new BrushFace(new BrushPlane(slopeNormal, d), material, UvAxes.Default),
            });
        }

        /// <summary>Stair: N convex step boxes (concave as one brush, so a brush list).</summary>
        public static IReadOnlyList<Brush> Stair(Vector3 origin, Vector3 stepSize, int steps, string material = DefaultMaterial)
        {
            if (steps < 1) throw new KernelException("Stair needs at least 1 step.");
            var result = new List<Brush>(steps);
            for (int i = 0; i < steps; i++)
            {
                var extents = new Vector3(stepSize.X, stepSize.Y * (i + 1), stepSize.Z);
                var center = origin + new Vector3(0, extents.Y * 0.5f, stepSize.Z * (i + 0.5f));
                result.Add(Box(center, extents, material));
            }
            return result;
        }

        /// <summary>
        /// Arch: trapezoidal wedge segments of a partial tube (lathe with
        /// angle range). Returns one convex wedge brush per segment.
        /// </summary>
        public static IReadOnlyList<Brush> Arch(
            Vector3 center, float innerRadius, float thickness, float depth,
            int segments, float startAngleDeg = 0f, float endAngleDeg = 180f,
            string material = DefaultMaterial)
        {
            if (segments < 1) throw new KernelException("Arch needs at least 1 segment.");
            float start = startAngleDeg * MathF.PI / 180f;
            float end = endAngleDeg * MathF.PI / 180f;
            float step = (end - start) / segments;
            var result = new List<Brush>(segments);

            for (int i = 0; i < segments; i++)
            {
                float a0 = start + step * i;
                float a1 = a0 + step;
                // Segment planes: inner face, outer face, two radial cut faces, two depth faces.
                float mid = (a0 + a1) * 0.5f;
                var radial = new Vector3(MathF.Cos(mid), MathF.Sin(mid), 0);

                var faces = new List<BrushFace>(6);
                // Outer / inner
                faces.Add(F(radial, Vector3.Dot(radial, center) + innerRadius + thickness));
                faces.Add(F(-radial, -(Vector3.Dot(radial, center) + innerRadius)));
                // Radial cuts: plane normal perpendicular to the arc tangent at a0/a1.
                var n0 = new Vector3(-MathF.Sin(a0), MathF.Cos(a0), 0); // forward at a0
                var n1 = new Vector3(MathF.Sin(a1), -MathF.Cos(a1), 0); // backward at a1
                var p0 = center + new Vector3(MathF.Cos(a0), MathF.Sin(a0), 0) * innerRadius;
                var p1 = center + new Vector3(MathF.Cos(a1), MathF.Sin(a1), 0) * innerRadius;
                faces.Add(F(-n0, -Vector3.Dot(n0, p0)));
                faces.Add(F(-n1, -Vector3.Dot(n1, p1)));
                // Depth
                faces.Add(F(Vector3.UnitZ, center.Z + depth * 0.5f));
                faces.Add(F(-Vector3.UnitZ, -(center.Z - depth * 0.5f)));

                faces.ForEach(f => f.MaterialId = material);
                result.Add(new Brush(faces));
            }
            return result;
        }
    }
}
