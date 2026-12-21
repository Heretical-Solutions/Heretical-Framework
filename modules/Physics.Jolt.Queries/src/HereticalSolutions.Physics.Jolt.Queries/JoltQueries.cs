using System.Collections.Generic;
using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    /// <summary>
    /// The result of a narrow-phase Jolt query: the hit body, the contact geometry, and the
    /// surface normal at the contact point.
    /// </summary>
    public struct JoltHit
    {
        /// <summary>
        /// The body that was hit. When the query missed, this is the default body ID
        /// (index/sequence 0), which is not the invalid sentinel — use the query's return
        /// value or hit count as the miss signal.
        /// </summary>
        public BodyID BodyID;

        /// <summary>
        /// The world-space contact point.
        /// </summary>
        public Vector3 Point;

        /// <summary>
        /// The world-space surface normal at the contact point; up when it cannot be resolved.
        /// </summary>
        public Vector3 Normal;

        /// <summary>
        /// The hit distance along the query direction (fraction times the maximum distance).
        /// </summary>
        public float Distance;

        /// <summary>
        /// The hit fraction along the query direction (0 at the origin, 1 at the maximum distance).
        /// </summary>
        public float Fraction;

        /// <summary>
        /// The penetration depth for overlap queries (0 for rays and casts).
        /// </summary>
        public float PenetrationDepth;

        /// <summary>
        /// The sub-shape identifier of the hit sub-shape (compound shapes).
        /// </summary>
        public uint SubShapeID2;

        /// <summary>
        /// True when <see cref="BodyID"/> refers to a valid body.
        /// </summary>
        public bool IsValid => BodyID.IsValid;
    }

    /// <summary>
    /// Engine-independent narrow-phase query surface over a Jolt <see cref="PhysicsSystem"/>:
    /// ray casts (closest and sorted multi-hit), sphere, box, and capsule sweeps, and point and
    /// sphere overlaps, with contact geometry and surface normals resolved through the system's
    /// body lock interface.
    /// </summary>
    public static class JoltQueries
    {
        /// <summary>
        /// Casts a ray and returns the closest hit within the maximum distance.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="origin">The ray origin.</param>
        /// <param name="direction">The ray direction; a zero direction falls back to +Z.</param>
        /// <param name="maxDistance">The maximum travel distance; the ray is normalized and scaled by it.</param>
        /// <param name="hit">The closest hit, or the default result when nothing was hit.</param>
        /// <returns>True when the ray hit a body.</returns>
        public static bool Raycast(PhysicsSystem system, Vector3 origin, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            if (system == null) return false;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return false;

            if (!narrowPhase.CastRay(MakeRay(origin, direction, maxDistance), out var r)) return false;

            hit = ToHit(system, r.BodyID, r.subShapeID2, origin, direction, maxDistance, r.Fraction);
            return true;
        }

        /// <summary>
        /// Casts a ray and returns every hit within the maximum distance, sorted by fraction.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="origin">The ray origin.</param>
        /// <param name="direction">The ray direction; a zero direction falls back to +Z.</param>
        /// <param name="maxDistance">The maximum travel distance; the ray is normalized and scaled by it.</param>
        /// <param name="results">Receives the hits, sorted along the ray; the list is cleared first.</param>
        /// <returns>The number of hits collected.</returns>
        public static int RaycastAll(PhysicsSystem system, Vector3 origin, Vector3 direction, float maxDistance, List<JoltHit> results)
        {
            results.Clear();
            if (system == null) return 0;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return 0;

            var hits = new List<RayCastResult>();
            narrowPhase.CastRay(MakeRay(origin, direction, maxDistance), new RayCastSettings(), CollisionCollectorType.AllHitSorted, hits);
            for (int i = 0; i < hits.Count; i++)
                results.Add(ToHit(system, hits[i].BodyID, hits[i].subShapeID2, origin, direction, maxDistance, hits[i].Fraction));
            return results.Count;
        }

        /// <summary>
        /// Sweeps a sphere along the direction and returns the closest hit within the maximum distance.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="origin">The sphere center at the start of the sweep.</param>
        /// <param name="radius">The sphere radius.</param>
        /// <param name="direction">The sweep direction; a zero direction falls back to +Z.</param>
        /// <param name="maxDistance">The maximum travel distance.</param>
        /// <param name="hit">The closest hit, or the default result when nothing was hit.</param>
        /// <returns>True when the sweep hit a body.</returns>
        public static bool SphereCast(PhysicsSystem system, Vector3 origin, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            if (system == null) return false;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return false;

            var shape = new SphereShapeSettings(radius).Create();
            if (shape == null) return false;
            try
            {
                var d = NormalizeDirection(direction);

                var results = new List<ShapeCastResult>();
                var com = CreateWorldTransform(origin, Matrix4x4.Identity);
                narrowPhase.CastShape(shape, com, d * maxDistance, Vector3.Zero, CollisionCollectorType.ClosestHit, results);
                if (results.Count == 0) return false;

                var r = results[0];
                hit = new JoltHit
                {
                    BodyID = r.BodyID2,
                    SubShapeID2 = r.SubShapeID2.Value,
                    Fraction = r.Fraction,
                    Distance = r.Fraction * maxDistance,
                    Point = r.ContactPointOn2,
                    PenetrationDepth = r.PenetrationDepth,
                };
                hit.Normal = SurfaceNormal(system, hit.BodyID, hit.SubShapeID2, hit.Point);
                return true;
            }
            finally
            {
                shape.Dispose();
            }
        }

        /// <summary>
        /// Sweeps an oriented box along the direction and returns the closest hit within the maximum distance.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="center">The box center at the start of the sweep.</param>
        /// <param name="halfExtents">The box half-extents.</param>
        /// <param name="rotation">The box orientation at the start of the sweep.</param>
        /// <param name="direction">The sweep direction; a zero direction falls back to +Z.</param>
        /// <param name="maxDistance">The maximum travel distance.</param>
        /// <param name="hit">The closest hit, or the default result when nothing was hit.</param>
        /// <returns>True when the sweep hit a body.</returns>
        public static bool BoxCast(PhysicsSystem system, Vector3 center, Vector3 halfExtents, Quaternion rotation, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            if (system == null) return false;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return false;

            var shape = new BoxShapeSettings(halfExtents).Create();
            if (shape == null) return false;
            try
            {
                var d = NormalizeDirection(direction);

                var com = CreateWorldTransform(center, Matrix4x4.CreateFromQuaternion(rotation));
                var results = new List<ShapeCastResult>();
                narrowPhase.CastShape(shape, com, d * maxDistance, Vector3.Zero, CollisionCollectorType.ClosestHit, results);
                if (results.Count == 0) return false;

                var r = results[0];
                hit = new JoltHit
                {
                    BodyID = r.BodyID2,
                    SubShapeID2 = r.SubShapeID2.Value,
                    Fraction = r.Fraction,
                    Distance = r.Fraction * maxDistance,
                    Point = r.ContactPointOn2,
                    PenetrationDepth = r.PenetrationDepth,
                };
                hit.Normal = SurfaceNormal(system, hit.BodyID, hit.SubShapeID2, hit.Point);
                return true;
            }
            finally
            {
                shape.Dispose();
            }
        }

        /// <summary>
        /// Sweeps a capsule along the direction and returns the closest hit within the maximum distance.
        /// The capsule spans <paramref name="point0"/> to <paramref name="point1"/> at the start of
        /// the sweep; its long axis is aligned with that segment.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="point0">One endpoint of the capsule axis at the start of the sweep.</param>
        /// <param name="point1">The other endpoint of the capsule axis at the start of the sweep.</param>
        /// <param name="radius">The capsule radius.</param>
        /// <param name="direction">The sweep direction; a zero direction falls back to +Z.</param>
        /// <param name="maxDistance">The maximum travel distance.</param>
        /// <param name="hit">The closest hit, or the default result when nothing was hit.</param>
        /// <returns>True when the sweep hit a body.</returns>
        public static bool CapsuleCast(PhysicsSystem system, Vector3 point0, Vector3 point1, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            if (system == null) return false;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return false;

            var mid = (point0 + point1) * 0.5f;
            var axis = point1 - point0;
            float half = axis.Length() * 0.5f;
            var rot = axis.LengthSquared() > 1e-8f ? CreateBasisMatrix(axis) : Matrix4x4.Identity;

            var shape = new CapsuleShapeSettings(half, radius).Create();
            if (shape == null) return false;
            try
            {
                var d = NormalizeDirection(direction);

                var com = CreateWorldTransform(mid, rot);
                var results = new List<ShapeCastResult>();
                narrowPhase.CastShape(shape, com, d * maxDistance, Vector3.Zero, CollisionCollectorType.ClosestHit, results);
                if (results.Count == 0) return false;

                var r = results[0];
                hit = new JoltHit
                {
                    BodyID = r.BodyID2,
                    SubShapeID2 = r.SubShapeID2.Value,
                    Fraction = r.Fraction,
                    Distance = r.Fraction * maxDistance,
                    Point = r.ContactPointOn2,
                    PenetrationDepth = r.PenetrationDepth,
                };
                hit.Normal = SurfaceNormal(system, hit.BodyID, hit.SubShapeID2, hit.Point);
                return true;
            }
            finally
            {
                shape.Dispose();
            }
        }

        /// <summary>
        /// Collects the bodies containing the point.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="point">The world-space point.</param>
        /// <param name="results">Receives the body identifiers containing the point; the list is cleared first.</param>
        /// <returns>The number of bodies collected.</returns>
        public static int OverlapPoint(PhysicsSystem system, Vector3 point, List<BodyID> results)
        {
            results.Clear();
            if (system == null) return 0;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return 0;

            var hits = new List<CollidePointResult>();
            narrowPhase.CollidePoint(point, CollisionCollectorType.AllHit, hits);
            for (int i = 0; i < hits.Count; i++)
                results.Add(hits[i].BodyID);
            return results.Count;
        }

        /// <summary>
        /// Collects the bodies whose shapes intersect the sphere, with penetration depth and
        /// penetration axis (normal) per hit.
        /// </summary>
        /// <param name="system">The running physics system to query.</param>
        /// <param name="center">The sphere center.</param>
        /// <param name="radius">The sphere radius.</param>
        /// <param name="results">Receives the overlap hits; the list is cleared first.</param>
        /// <returns>The number of bodies collected.</returns>
        public static int OverlapSphere(PhysicsSystem system, Vector3 center, float radius, List<JoltHit> results)
        {
            results.Clear();
            if (system == null) return 0;
            var narrowPhase = system.NarrowPhaseQuery;
            if (narrowPhase.IsNull) return 0;

            var shape = new SphereShapeSettings(radius).Create();
            if (shape == null) return 0;
            try
            {
                var hits = new List<CollideShapeResult>();
                narrowPhase.CollideShape(shape, Vector3.One, CreateWorldTransform(center, Matrix4x4.Identity), Vector3.Zero, CollisionCollectorType.AllHit, hits);
                for (int i = 0; i < hits.Count; i++)
                {
                    var r = hits[i];
                    var h = new JoltHit
                    {
                        BodyID = r.BodyID2,
                        SubShapeID2 = r.SubShapeID2.Value,
                        PenetrationDepth = r.PenetrationDepth,
                        Point = r.ContactPointOn2,
                    };
                    h.Normal = r.PenetrationAxis;
                    results.Add(h);
                }
                return results.Count;
            }
            finally
            {
                shape.Dispose();
            }
        }

        /// <summary>
        /// Builds the world transform for a shape placed at <paramref name="position"/> with the
        /// given rotation matrix. The JoltPhysicsSharp binding consumes placement matrices in the
        /// System.Numerics row-vector convention (measured at binding 2.26.0): the 3x3 factor's
        /// rows are the images of the basis vectors and the translation is read from the last row
        /// (M41/M42/M43). The rotation factor and the translation are therefore laid out in that
        /// convention.
        /// </summary>
        static Matrix4x4 CreateWorldTransform(Vector3 position, Matrix4x4 rotation)
        {
            return new Matrix4x4(
                rotation.M11, rotation.M12, rotation.M13, 0f,
                rotation.M21, rotation.M22, rotation.M23, 0f,
                rotation.M31, rotation.M32, rotation.M33, 0f,
                position.X, position.Y, position.Z, 1f);
        }

        static Ray MakeRay(Vector3 origin, Vector3 direction, float maxDistance)
        {
            var d = NormalizeDirection(direction);
            return new Ray(origin, d * maxDistance);
        }

        static Vector3 NormalizeDirection(Vector3 direction)
        {
            var d = direction;
            if (d.LengthSquared() < 1e-12f) d = Vector3.UnitZ;
            return Vector3.Normalize(d);
        }

        static JoltHit ToHit(PhysicsSystem system, BodyID id, uint subShapeID2, Vector3 origin, Vector3 direction, float maxDistance, float fraction)
        {
            var d = direction;
            if (d.LengthSquared() > 0f) d = Vector3.Normalize(d);
            var point = origin + d * (fraction * maxDistance);
            var h = new JoltHit
            {
                BodyID = id,
                SubShapeID2 = subShapeID2,
                Fraction = fraction,
                Distance = fraction * maxDistance,
                Point = point,
            };
            h.Normal = SurfaceNormal(system, id, subShapeID2, point);
            return h;
        }

        static Vector3 SurfaceNormal(PhysicsSystem system, BodyID id, uint subShapeID2, Vector3 worldPoint)
        {
            var locks = system.BodyLockInterface;
            var lk = new BodyLockRead();
            locks.LockRead(id, out lk);
            if (!lk.Succeeded)
            {
                locks.UnlockRead(lk);
                return Vector3.UnitY;
            }
            var n = lk.Body.GetWorldSpaceSurfaceNormal(new SubShapeID(subShapeID2), worldPoint);
            locks.UnlockRead(lk);
            return n == Vector3.Zero ? Vector3.UnitY : n;
        }

        /// <summary>
        /// Builds the rotation matrix that maps the local Y axis onto <paramref name="yAxis"/>:
        /// a right-handed orthonormal basis whose rows are the images of the basis vectors
        /// (row 1 — the local Y image — is the normalized segment direction), matching the
        /// binding's row-vector placement convention. Jolt's capsule is Y-axis aligned.
        /// </summary>
        static Matrix4x4 CreateBasisMatrix(Vector3 yAxis)
        {
            var y = Vector3.Normalize(yAxis);
            var reference = System.Math.Abs(y.Z) < 0.999f ? Vector3.UnitZ : Vector3.UnitX;
            var x = Vector3.Normalize(Vector3.Cross(reference, y));
            var z = Vector3.Cross(x, y);
            return new Matrix4x4(
                x.X, x.Y, x.Z, 0f,
                y.X, y.Y, y.Z, 0f,
                z.X, z.Y, z.Z, 0f,
                0f, 0f, 0f, 1f);
        }
    }
}