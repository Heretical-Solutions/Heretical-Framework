using System.Collections.Generic;
using HereticalSolutions.Physics.Jolt;
using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public static class JoltSceneQueries
    {
        public static JoltPhysicsScene Scene => UnityEngine.Object.FindObjectOfType<JoltPhysicsScene>();

        public static bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var system = NativeSystem();
            if (system == null) return false;
            return JoltQueries.Raycast(system, JoltConversionHelpers.ToNumerics(origin), JoltConversionHelpers.ToNumerics(direction), maxDistance, out hit);
        }

        public static bool Raycast(UnityEngine.Ray ray, float maxDistance, out JoltHit hit)
        {
            return Raycast(ray.origin, ray.direction, maxDistance, out hit);
        }

        public static int RaycastAll(Vector3 origin, Vector3 direction, float maxDistance, List<JoltHit> results)
        {
            results.Clear();
            var system = NativeSystem();
            if (system == null) return 0;
            return JoltQueries.RaycastAll(system, JoltConversionHelpers.ToNumerics(origin), JoltConversionHelpers.ToNumerics(direction), maxDistance, results);
        }

        public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var system = NativeSystem();
            if (system == null) return false;
            return JoltQueries.SphereCast(system, JoltConversionHelpers.ToNumerics(origin), radius, JoltConversionHelpers.ToNumerics(direction), maxDistance, out hit);
        }

        public static bool BoxCast(Vector3 center, Vector3 halfExtents, Quaternion rotation, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var system = NativeSystem();
            if (system == null) return false;
            return JoltQueries.BoxCast(system, JoltConversionHelpers.ToNumerics(center), JoltConversionHelpers.ToNumerics(halfExtents), JoltConversionHelpers.ToNumerics(rotation), JoltConversionHelpers.ToNumerics(direction), maxDistance, out hit);
        }

        public static bool CapsuleCast(Vector3 point0, Vector3 point1, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            hit = default;
            var system = NativeSystem();
            if (system == null) return false;
            return JoltQueries.CapsuleCast(system, JoltConversionHelpers.ToNumerics(point0), JoltConversionHelpers.ToNumerics(point1), radius, JoltConversionHelpers.ToNumerics(direction), maxDistance, out hit);
        }

        public static int OverlapPoint(Vector3 point, List<BodyID> results)
        {
            results.Clear();
            var system = NativeSystem();
            if (system == null) return 0;
            return JoltQueries.OverlapPoint(system, JoltConversionHelpers.ToNumerics(point), results);
        }

        public static int OverlapSphere(Vector3 center, float radius, List<JoltHit> results)
        {
            results.Clear();
            var system = NativeSystem();
            if (system == null) return 0;
            return JoltQueries.OverlapSphere(system, JoltConversionHelpers.ToNumerics(center), radius, results);
        }

        static PhysicsSystem NativeSystem()
        {
            var scene = Scene;
            if (scene == null || !scene.IsRunning) return null;
            return scene.Engine?.NativeSystem;
        }
    }
}