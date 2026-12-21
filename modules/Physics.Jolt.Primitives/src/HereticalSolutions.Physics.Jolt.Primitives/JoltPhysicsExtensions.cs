using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public struct JoltRaycastHit
    {
        public uint BodyID;
        public Vector3 Position;
        public float Fraction;
        public bool Hit;
    }

    public unsafe static partial class JoltPhysicsExtensions
    {
        private static readonly object lockObj = new object();
        private static readonly List<uint> overlapResults = new List<uint>();

        [LibraryImport("joltc")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static partial bool JPH_BroadPhaseQuery_CollideAABox(
            nint query,
            BoundingBox* box,
            delegate* unmanaged<nint, uint, float> callback,
            nint userData,
            nint broadPhaseLayerFilter,
            nint objectLayerFilter);

        [LibraryImport("joltc")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static partial bool JPH_BroadPhaseQuery_CollideSphere(
            nint query,
            Vector3* center,
            float radius,
            delegate* unmanaged<nint, uint, float> callback,
            nint userData,
            nint broadPhaseLayerFilter,
            nint objectLayerFilter);

        [UnmanagedCallersOnly]
        private static unsafe float CollectOverlapBody(IntPtr context, uint bodyID)
        {
            overlapResults.Add(bodyID);
            return 0.0f;
        }

        public static bool Raycast(
            this JoltPhysicsEngine engine,
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            out JoltRaycastHit hit)
        {
            hit = default;
            var narrowPhaseQuery = engine.NativeSystem.NarrowPhaseQuery;
            if (narrowPhaseQuery.IsNull)
                return false;

            var ray = new Ray(origin, Vector3.Normalize(direction) * maxDistance);

            if (narrowPhaseQuery.CastRay(ray, out RayCastResult result))
            {
                hit = new JoltRaycastHit
                {
                    BodyID = result.BodyID.ID,
                    Position = origin + direction * result.Fraction,
                    Fraction = result.Fraction,
                    Hit = true
                };
                return true;
            }

            return false;
        }

        public static unsafe bool OverlapBox(
            this JoltPhysicsEngine engine,
            Vector3 center,
            Vector3 halfExtent,
            out uint[] hitBodyIDs)
        {
            hitBodyIDs = null;
            var broadPhaseQuery = engine.NativeSystem.BroadPhaseQuery;
            if (broadPhaseQuery.IsNull)
                return false;

            lock (lockObj)
            {
                overlapResults.Clear();

                var box = new BoundingBox(center - halfExtent, center + halfExtent);
                JPH_BroadPhaseQuery_CollideAABox(
                    broadPhaseQuery.Handle, &box, &CollectOverlapBody,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

                if (overlapResults.Count > 0)
                {
                    hitBodyIDs = overlapResults.ToArray();
                    return true;
                }
            }

            return false;
        }

        public static unsafe bool OverlapSphere(
            this JoltPhysicsEngine engine,
            Vector3 center,
            float radius,
            out uint[] hitBodyIDs)
        {
            hitBodyIDs = null;
            var broadPhaseQuery = engine.NativeSystem.BroadPhaseQuery;
            if (broadPhaseQuery.IsNull)
                return false;

            lock (lockObj)
            {
                overlapResults.Clear();

                JPH_BroadPhaseQuery_CollideSphere(
                    broadPhaseQuery.Handle, &center, radius, &CollectOverlapBody,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

                if (overlapResults.Count > 0)
                {
                    hitBodyIDs = overlapResults.ToArray();
                    return true;
                }
            }

            return false;
        }
    }
}