using System;
using System.Collections.Generic;
using BVec3 = System.Numerics.Vector3;
using BQuat = System.Numerics.Quaternion;
using BepuPhysics.Trees;
using BepuUtilities;
using BepuMesh = BepuPhysics.Collidables.Mesh;
using System.Runtime.CompilerServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;

namespace Heretical.Bepu
{
    public struct BepuHit
    {
        public BepuBody Body;
        public CollidableReference Collidable;
        public UVector3 Point;
        public UVector3 Normal;
        public float Distance;
        public bool IsValid => Collidable.Packed != 0;
    }

    public static class BepuQueries
    {
        public static BepuWorld World => BepuWorld.Instance;

        struct ClosestRayHandler : IRayHitHandler
        {
            public float T;
            public BVec3 Normal;
            public CollidableReference Collidable;
            public UVector3 Origin;
            public BVec3 Direction;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool AllowTest(CollidableReference collidable) => true;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool AllowTest(CollidableReference collidable, int childIndex) => true;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void OnRayHit(in RayData ray, ref float maximumT, float t, BVec3 normal, CollidableReference collidable, int childIndex)
            {
                maximumT = t;
                T = t;
                Normal = normal;
                Collidable = collidable;
            }
        }

        struct AllRayHandler : IRayHitHandler
        {
            public List<BepuHit> Hits;
            public UVector3 Origin;
            public BVec3 Direction;
            public float MaximumDistance;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool AllowTest(CollidableReference collidable) => true;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool AllowTest(CollidableReference collidable, int childIndex) => true;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void OnRayHit(in RayData ray, ref float maximumT, float t, BVec3 normal, CollidableReference collidable, int childIndex)
            {
                Hits.Add(new BepuHit
                {
                    Collidable = collidable,
                    Normal = normal.ToUnity(),
                    Distance = t * MaximumDistance,
                    Point = (Origin.ToBepu() + Direction * (t * MaximumDistance)).ToUnity(),
                });
            }
        }

        struct ClosestSweepHandler : ISweepHitHandler
        {
            public float T;
            public BVec3 Normal;
            public BVec3 HitLocation;
            public CollidableReference Collidable;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool AllowTest(CollidableReference collidable) => true;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool AllowTest(CollidableReference collidable, int childIndex) => true;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void OnHit(ref float maximumT, float t, BVec3 hitLocation, BVec3 hitNormal, CollidableReference collidable)
            {
                maximumT = t;
                T = t;
                HitLocation = hitLocation;
                Normal = hitNormal;
                Collidable = collidable;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void OnHitAtZeroT(ref float maximumT, CollidableReference collidable)
            {
                maximumT = 0f;
                T = 0f;
                Collidable = collidable;
            }
        }

        public static bool Raycast(UVector3 origin, UVector3 direction, float maxDistance, out BepuHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !BepuWorld.IsInitialized) return false;

            var d = direction;
            if (d.sqrMagnitude < 1e-12f) d = UVector3.forward;
            d.Normalize();

            var handler = new ClosestRayHandler
            {
                T = float.MaxValue,
                Origin = origin,
                Direction = d.ToBepu(),
                Collidable = default,
            };
            // Bepu's t is a multiplier on the supplied direction, so the direction must be the
            // full displacement for maxDistance to mean anything.
            w.Simulation.RayCast(origin.ToBepu(), d.ToBepu() * maxDistance, float.MaxValue, w.Pool, ref handler);
            if (handler.T >= float.MaxValue) return false;

            hit.Collidable = handler.Collidable;
            hit.Distance = handler.T * maxDistance;
            hit.Normal = handler.Normal.ToUnity();
            hit.Point = origin + d * hit.Distance;
            hit.Body = Resolve(w, handler.Collidable);
            return true;
        }

        public static bool Raycast(UnityEngine.Ray ray, float maxDistance, out BepuHit hit) =>
            Raycast(ray.origin, ray.direction, maxDistance, out hit);

        public static int RaycastAll(UVector3 origin, UVector3 direction, float maxDistance, List<BepuHit> results)
        {
            results.Clear();
            var w = World;
            if (w == null || !BepuWorld.IsInitialized) return 0;

            var d = direction;
            if (d.sqrMagnitude < 1e-12f) d = UVector3.forward;
            d.Normalize();

            var handler = new AllRayHandler { Hits = results, Origin = origin, Direction = d.ToBepu(), MaximumDistance = maxDistance };
            w.Simulation.RayCast(origin.ToBepu(), d.ToBepu() * maxDistance, float.MaxValue, w.Pool, ref handler);
            for (int i = 0; i < results.Count; i++)
            {
                var h = results[i];
                h.Body = Resolve(w, h.Collidable);
                results[i] = h;
            }
            return results.Count;
        }

        public static bool SphereCast(UVector3 origin, float radius, UVector3 direction, float maxDistance, out BepuHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !BepuWorld.IsInitialized) return false;

            var d = direction;
            if (d.sqrMagnitude < 1e-12f) d = UVector3.forward;
            d.Normalize();

            var shape = new Sphere(radius);
            var pose = new RigidPose(origin.ToBepu(), BQuat.Identity);
            var velocity = new BodyVelocity(d.ToBepu() * maxDistance);
            var handler = new ClosestSweepHandler { T = float.MaxValue };
            w.Simulation.Sweep(shape, pose, velocity, float.MaxValue, w.Pool, ref handler);
            if (handler.T >= float.MaxValue) return false;

            hit.Collidable = handler.Collidable;
            hit.Distance = handler.T * maxDistance;
            hit.Normal = handler.Normal.ToUnity();
            hit.Point = origin + d * hit.Distance;
            hit.Body = Resolve(w, handler.Collidable);
            return true;
        }

        public static bool BoxCast(UVector3 center, UVector3 halfExtents, Quaternion rotation, UVector3 direction, float maxDistance, out BepuHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !BepuWorld.IsInitialized) return false;

            var d = direction;
            if (d.sqrMagnitude < 1e-12f) d = UVector3.forward;
            d.Normalize();

            var shape = new Box(halfExtents.x * 2f, halfExtents.y * 2f, halfExtents.z * 2f);
            var pose = new RigidPose(center.ToBepu(), rotation.ToBepu());
            var velocity = new BodyVelocity(d.ToBepu() * maxDistance);
            var handler = new ClosestSweepHandler { T = float.MaxValue };
            w.Simulation.Sweep(shape, pose, velocity, float.MaxValue, w.Pool, ref handler);
            if (handler.T >= float.MaxValue) return false;

            hit.Collidable = handler.Collidable;
            hit.Distance = handler.T * maxDistance;
            hit.Normal = handler.Normal.ToUnity();
            hit.Point = center + d * hit.Distance;
            hit.Body = Resolve(w, handler.Collidable);
            return true;
        }

        public static bool CapsuleCast(UVector3 point0, UVector3 point1, float radius, UVector3 direction, float maxDistance, out BepuHit hit)
        {
            hit = default;
            var w = World;
            if (w == null || !BepuWorld.IsInitialized) return false;

            var axis = point1 - point0;
            var mid = (point0 + point1) * 0.5f;
            var length = MathF.Max(0f, axis.magnitude - 2f * radius);
            var rot = axis.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(axis) : Quaternion.identity;

            var shape = new Capsule(radius, length);
            var pose = new RigidPose(mid.ToBepu(), rot.ToBepu());
            var d = direction;
            if (d.sqrMagnitude < 1e-12f) d = UVector3.forward;
            d.Normalize();
            var velocity = new BodyVelocity(d.ToBepu() * maxDistance);
            var handler = new ClosestSweepHandler { T = float.MaxValue };
            w.Simulation.Sweep(shape, pose, velocity, float.MaxValue, w.Pool, ref handler);
            if (handler.T >= float.MaxValue) return false;

            hit.Collidable = handler.Collidable;
            hit.Distance = handler.T * maxDistance;
            hit.Normal = handler.Normal.ToUnity();
            hit.Point = mid + d * hit.Distance;
            hit.Body = Resolve(w, handler.Collidable);
            return true;
        }

        public static int OverlapSphere(UVector3 center, float radius, List<BepuHit> results)
        {
            results.Clear();
            var w = World;
            if (w == null || !BepuWorld.IsInitialized) return 0;

            var min = center.ToBepu() - new BVec3(radius, radius, radius);
            var max = center.ToBepu() + new BVec3(radius, radius, radius);
            var collector = new OverlapCollector { world = w, results = results };
            w.Simulation.BroadPhase.GetOverlaps(min, max, w.Pool, ref collector);
            return results.Count;
        }

        struct OverlapCollector : IBreakableForEach<CollidableReference>
        {
            public BepuWorld world;
            public List<BepuHit> results;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool LoopBody(CollidableReference collidable)
            {
                results.Add(new BepuHit { Collidable = collidable, Body = world.TryResolve(collidable, out var b) ? b : null });
                return true;
            }
        }

        static BepuBody Resolve(BepuWorld w, CollidableReference reference)
        {
            w.TryResolve(reference, out var body);
            return body;
        }
    }
}
