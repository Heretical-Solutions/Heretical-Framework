using System;
using System.Collections.Generic;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JMatrix4x4 = System.Numerics.Matrix4x4;
using JRay = JoltPhysicsSharp.Ray;

namespace Heretical.Jolt
{
    public struct JoltHit
    {
        public JoltBody Body;
        public BodyID BodyID;
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;
        public float Fraction;
        public float PenetrationDepth;
        public uint SubShapeID2;
        public bool IsValid => BodyID.IsValid;
    }

    public static class JoltQueries
    {
        public static JoltWorld World => JoltWorld.Instance;

        static JRay MakeRay(Vector3 origin, Vector3 direction, float maxDistance)
        {
            var d = direction;
            if (d.sqrMagnitude < 1e-12f) d = Vector3.forward;
            d.Normalize();
            return new JRay(origin.ToJolt(), d.ToJolt() * maxDistance);
        }

        public static bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return false;

            var r = new RayCastResult();
            if (!w.NarrowPhase.CastRay(MakeRay(origin, direction, maxDistance), out r)) return false;

            hit = ToHit(w, r.BodyID, r.subShapeID2, origin, direction, maxDistance, r.Fraction);
            return true;
        }

        public static bool Raycast(UnityEngine.Ray ray, float maxDistance, out JoltHit hit) => Raycast(ray.origin, ray.direction, maxDistance, out hit);

        public static int RaycastAll(Vector3 origin, Vector3 direction, float maxDistance, List<JoltHit> results)
        {
            results.Clear();
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return 0;

            var hits = new List<RayCastResult>();
            w.NarrowPhase.CastRay(MakeRay(origin, direction, maxDistance), new RayCastSettings(), CollisionCollectorType.AllHitSorted, hits);
            for (int i = 0; i < hits.Count; i++)
                results.Add(ToHit(w, hits[i].BodyID, hits[i].subShapeID2, origin, direction, maxDistance, hits[i].Fraction));
            return results.Count;
        }

        public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return false;

            var shape = new SphereShapeSettings(radius).Create();
            if (shape == null) return false;
            try
            {
                var d = direction;
                if (d.sqrMagnitude < 1e-12f) d = Vector3.forward;
                d.Normalize();

                var results = new List<ShapeCastResult>();
                var com = JMatrix4x4.CreateTranslation(origin.ToJolt());
                w.NarrowPhase.CastShape(shape, com, d.ToJolt() * maxDistance, Vector3.zero.ToJolt(), CollisionCollectorType.ClosestHit, results);
                if (results.Count == 0) return false;

                var r = results[0];
                hit = new JoltHit
                {
                    BodyID = r.BodyID2,
                    SubShapeID2 = r.SubShapeID2.Value,
                    Fraction = r.Fraction,
                    Distance = r.Fraction * maxDistance,
                    Point = r.ContactPointOn2.ToUnity(),
                    PenetrationDepth = r.PenetrationDepth,
                };
                hit.Body = Resolve(w, hit.BodyID);
                hit.Normal = SurfaceNormal(w, hit.BodyID, hit.SubShapeID2, hit.Point);
                return true;
            }
            finally { shape.Dispose(); }
        }

        public static bool BoxCast(Vector3 center, Vector3 halfExtents, Quaternion rotation, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return false;

            var shape = new BoxShapeSettings(halfExtents.ToJolt()).Create();
            if (shape == null) return false;
            try
            {
                var d = direction;
                if (d.sqrMagnitude < 1e-12f) d = Vector3.forward;
                d.Normalize();

                var com = Matrix4x4.TRS(center, rotation, Vector3.one).ToJolt();
                var results = new List<ShapeCastResult>();
                w.NarrowPhase.CastShape(shape, com, d.ToJolt() * maxDistance, Vector3.zero.ToJolt(), CollisionCollectorType.ClosestHit, results);
                if (results.Count == 0) return false;

                var r = results[0];
                hit = new JoltHit
                {
                    BodyID = r.BodyID2,
                    SubShapeID2 = r.SubShapeID2.Value,
                    Fraction = r.Fraction,
                    Distance = r.Fraction * maxDistance,
                    Point = r.ContactPointOn2.ToUnity(),
                    PenetrationDepth = r.PenetrationDepth,
                };
                hit.Body = Resolve(w, hit.BodyID);
                hit.Normal = SurfaceNormal(w, hit.BodyID, hit.SubShapeID2, hit.Point);
                return true;
            }
            finally { shape.Dispose(); }
        }

        public static bool CapsuleCast(Vector3 point0, Vector3 point1, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return false;

            var mid = (point0 + point1) * 0.5f;
            var axis = point1 - point0;
            float half = axis.magnitude * 0.5f;
            var rot = axis.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(axis) : Quaternion.identity;

            var shape = new CapsuleShapeSettings(half, radius).Create();
            if (shape == null) return false;
            try
            {
                var d = direction;
                if (d.sqrMagnitude < 1e-12f) d = Vector3.forward;
                d.Normalize();

                var com = Matrix4x4.TRS(mid, rot, Vector3.one).ToJolt();
                var results = new List<ShapeCastResult>();
                w.NarrowPhase.CastShape(shape, com, d.ToJolt() * maxDistance, Vector3.zero.ToJolt(), CollisionCollectorType.ClosestHit, results);
                if (results.Count == 0) return false;

                var r = results[0];
                hit = new JoltHit
                {
                    BodyID = r.BodyID2,
                    SubShapeID2 = r.SubShapeID2.Value,
                    Fraction = r.Fraction,
                    Distance = r.Fraction * maxDistance,
                    Point = r.ContactPointOn2.ToUnity(),
                    PenetrationDepth = r.PenetrationDepth,
                };
                hit.Body = Resolve(w, hit.BodyID);
                hit.Normal = SurfaceNormal(w, hit.BodyID, hit.SubShapeID2, hit.Point);
                return true;
            }
            finally { shape.Dispose(); }
        }

        public static int OverlapPoint(Vector3 point, List<BodyID> results)
        {
            results.Clear();
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return 0;
            var hits = new List<CollidePointResult>();
            w.NarrowPhase.CollidePoint(point.ToJolt(), CollisionCollectorType.AllHit, hits);
            for (int i = 0; i < hits.Count; i++) results.Add(hits[i].BodyID);
            return results.Count;
        }

        public static int OverlapSphere(Vector3 center, float radius, List<JoltHit> results)
        {
            results.Clear();
            var w = World;
            if (w == null || !JoltWorld.IsInitialized) return 0;

            var shape = new SphereShapeSettings(radius).Create();
            if (shape == null) return 0;
            try
            {
                var hits = new List<CollideShapeResult>();
                w.NarrowPhase.CollideShape(shape, JVector3.One, JMatrix4x4.CreateTranslation(center.ToJolt()), Vector3.zero.ToJolt(), CollisionCollectorType.AllHit, hits);
                for (int i = 0; i < hits.Count; i++)
                {
                    var r = hits[i];
                    var h = new JoltHit
                    {
                        BodyID = r.BodyID2,
                        SubShapeID2 = r.SubShapeID2.Value,
                        PenetrationDepth = r.PenetrationDepth,
                        Point = r.ContactPointOn2.ToUnity(),
                    };
                    h.Body = Resolve(w, h.BodyID);
                    h.Normal = r.PenetrationAxis.ToUnity();
                    results.Add(h);
                }
                return results.Count;
            }
            finally { shape.Dispose(); }
        }

        static JoltHit ToHit(JoltWorld w, BodyID id, uint subShapeID2, Vector3 origin, Vector3 direction, float maxDistance, float fraction)
        {
            var d = direction;
            d.Normalize();
            var point = origin + d * (fraction * maxDistance);
            var h = new JoltHit
            {
                BodyID = id,
                SubShapeID2 = subShapeID2,
                Fraction = fraction,
                Distance = fraction * maxDistance,
                Point = point,
            };
            h.Body = Resolve(w, id);
            h.Normal = SurfaceNormal(w, id, subShapeID2, point);
            return h;
        }

        static JoltBody Resolve(JoltWorld w, BodyID id)
        {
            w.TryGetBody(id.ID, out var b);
            return b;
        }

        static Vector3 SurfaceNormal(JoltWorld w, BodyID id, uint subShapeID2, Vector3 worldPoint)
        {
            var lk = new BodyLockRead();
            w.BodyLocks.LockRead(id, out lk);
            if (!lk.Succeeded)
            {
                w.BodyLocks.UnlockRead(lk);
                return Vector3.up;
            }
            var n = lk.Body.GetWorldSpaceSurfaceNormal(new SubShapeID(subShapeID2), worldPoint.ToJolt()).ToUnity();
            w.BodyLocks.UnlockRead(lk);
            return n == Vector3.zero ? Vector3.up : n;
        }
    }
}
