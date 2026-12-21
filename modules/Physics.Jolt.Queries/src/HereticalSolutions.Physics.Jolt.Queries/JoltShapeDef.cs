using System;
using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    /// <summary>
    /// The shape kind a <see cref="JoltShapeDef"/> builds.
    /// </summary>
    public enum JoltShapeKind
    {
        /// <summary>A box of the given <see cref="JoltShapeDef.halfSize"/>.</summary>
        Box,

        /// <summary>A sphere of the given <see cref="JoltShapeDef.radius"/>.</summary>
        Sphere,

        /// <summary>A capsule of the given <see cref="JoltShapeDef.halfHeight"/> and <see cref="JoltShapeDef.radius"/>.</summary>
        Capsule,

        /// <summary>A cylinder of the given <see cref="JoltShapeDef.halfHeight"/> and <see cref="JoltShapeDef.radius"/>.</summary>
        Cylinder,

        /// <summary>A tapered capsule of the given <see cref="JoltShapeDef.halfHeight"/>, <see cref="JoltShapeDef.topRadius"/>, and <see cref="JoltShapeDef.bottomRadius"/>.</summary>
        TaperedCapsule,

        /// <summary>A tapered cylinder of the given <see cref="JoltShapeDef.halfHeight"/>, <see cref="JoltShapeDef.topRadius"/>, and <see cref="JoltShapeDef.bottomRadius"/>.</summary>
        TaperedCylinder,

        /// <summary>An infinite plane of the given <see cref="JoltShapeDef.planeNormal"/>, <see cref="JoltShapeDef.planeDistance"/>, and <see cref="JoltShapeDef.planeHalfExtent"/>.</summary>
        Plane,

        /// <summary>A convex hull of the points in <see cref="JoltShapeDef.hullPoints"/>.</summary>
        ConvexHull,

        /// <summary>A triangle mesh of the vertices in <see cref="JoltShapeDef.meshVertices"/> and the triangles in <see cref="JoltShapeDef.meshTriangles"/>.</summary>
        TriangleMesh,
    }

    /// <summary>
    /// A parameterized Jolt shape definition: kind plus dimensions, built into Jolt shape
    /// settings with an explicit uniform or per-axis scale. The caller owns the returned
    /// <see cref="ShapeSettings"/>; create a shape from it and dispose the settings when done.
    /// </summary>
    [Serializable]
    public class JoltShapeDef
    {
        /// <summary>
        /// The shape kind to build. Defaults to <see cref="JoltShapeKind.Box"/>.
        /// </summary>
        public JoltShapeKind kind = JoltShapeKind.Box;

        /// <summary>
        /// The box half-extents (kind <see cref="JoltShapeKind.Box"/>). Defaults to a 1m cube.
        /// </summary>
        public Vector3 halfSize = new Vector3(0.5f, 0.5f, 0.5f);

        /// <summary>
        /// The sphere/capsule/cylinder radius. Defaults to 0.5.
        /// </summary>
        public float radius = 0.5f;

        /// <summary>
        /// The half-height of the capsule/cylinder/tapered shapes. Defaults to 0.5.
        /// </summary>
        public float halfHeight = 0.5f;

        /// <summary>
        /// The top radius of the tapered capsule/cylinder. Defaults to 0.5.
        /// </summary>
        public float topRadius = 0.5f;

        /// <summary>
        /// The bottom radius of the tapered capsule/cylinder. Defaults to 0.5.
        /// </summary>
        public float bottomRadius = 0.5f;

        /// <summary>
        /// The convex radius applied to the box and cylinder kinds. Defaults to 0.05.
        /// </summary>
        public float convexRadius = 0.05f;

        /// <summary>
        /// The plane normal (kind <see cref="JoltShapeKind.Plane"/>); normalized when nonzero.
        /// Defaults to up.
        /// </summary>
        public Vector3 planeNormal = Vector3.UnitY;

        /// <summary>
        /// The plane distance from the origin (kind <see cref="JoltShapeKind.Plane"/>). Defaults to 0.
        /// </summary>
        public float planeDistance;

        /// <summary>
        /// The plane half-extent (kind <see cref="JoltShapeKind.Plane"/>). Defaults to 500.
        /// </summary>
        public float planeHalfExtent = 500f;

        /// <summary>
        /// The hull points (kind <see cref="JoltShapeKind.ConvexHull"/>). When null or empty the
        /// build falls back to a 1m cube.
        /// </summary>
        public Vector3[] hullPoints;

        /// <summary>
        /// The mesh vertices (kind <see cref="JoltShapeKind.TriangleMesh"/>). When null or empty
        /// the build falls back to a 1m cube.
        /// </summary>
        public Vector3[] meshVertices;

        /// <summary>
        /// The mesh triangles (kind <see cref="JoltShapeKind.TriangleMesh"/>), used verbatim. When
        /// null or empty the build falls back to a 1m cube.
        /// </summary>
        public IndexedTriangle[] meshTriangles;

        /// <summary>
        /// Builds the shape settings for this definition, applying the scale to the dimensions:
        /// per-axis for the box half-size, hull points, and mesh vertices, and the X component
        /// for the radii and heights (Jolt primitives scale uniformly).
        /// </summary>
        /// <param name="scale">The scale to apply; pass one for no scaling.</param>
        /// <returns>The shape settings; the caller owns and must dispose them.</returns>
        public ShapeSettings Build(Vector3 scale)
        {
            switch (kind)
            {
                case JoltShapeKind.Box:
                    return new BoxShapeSettings(new Vector3(halfSize.X * scale.X, halfSize.Y * scale.Y, halfSize.Z * scale.Z), convexRadius);
                case JoltShapeKind.Sphere:
                    return new SphereShapeSettings(radius * Uniform(scale));
                case JoltShapeKind.Capsule:
                    return new CapsuleShapeSettings(halfHeight * scale.Y, radius * Uniform(scale));
                case JoltShapeKind.Cylinder:
                    return new CylinderShapeSettings(halfHeight * scale.Y, radius * Uniform(scale), convexRadius);
                case JoltShapeKind.TaperedCapsule:
                    return new TaperedCapsuleShapeSettings(halfHeight * scale.Y, topRadius * Uniform(scale), bottomRadius * Uniform(scale));
                case JoltShapeKind.TaperedCylinder:
                    return new TaperedCylinderShapeSettings(halfHeight * scale.Y, topRadius * Uniform(scale), bottomRadius * Uniform(scale));
                case JoltShapeKind.Plane:
                    return new PlaneShapeSettings(new Plane(NormalizePlaneNormal(planeNormal), planeDistance), null, planeHalfExtent);
                case JoltShapeKind.ConvexHull:
                    return BuildHull(scale);
                case JoltShapeKind.TriangleMesh:
                    return BuildMesh(scale);
                default:
                    return new BoxShapeSettings(new Vector3(0.5f, 0.5f, 0.5f), convexRadius);
            }
        }

        ShapeSettings BuildHull(Vector3 scale)
        {
            if (hullPoints == null || hullPoints.Length == 0)
                return new BoxShapeSettings(new Vector3(0.5f, 0.5f, 0.5f), 0.05f);

            var pts = new Vector3[hullPoints.Length];
            for (int i = 0; i < hullPoints.Length; i++)
                pts[i] = new Vector3(hullPoints[i].X * scale.X, hullPoints[i].Y * scale.Y, hullPoints[i].Z * scale.Z);
            return new ConvexHullShapeSettings(pts, 0.05f);
        }

        ShapeSettings BuildMesh(Vector3 scale)
        {
            if (meshVertices == null || meshVertices.Length == 0 || meshTriangles == null || meshTriangles.Length == 0)
                return new BoxShapeSettings(new Vector3(0.5f, 0.5f, 0.5f), 0.05f);

            var verts = new Vector3[meshVertices.Length];
            for (int i = 0; i < meshVertices.Length; i++)
                verts[i] = new Vector3(meshVertices[i].X * scale.X, meshVertices[i].Y * scale.Y, meshVertices[i].Z * scale.Z);
            return new MeshShapeSettings(verts, meshTriangles);
        }

        static float Uniform(Vector3 s)
        {
            return s.X;
        }

        static Vector3 NormalizePlaneNormal(Vector3 n)
        {
            if (n.LengthSquared() > 0f)
                return Vector3.Normalize(n);
            return n;
        }
    }
}