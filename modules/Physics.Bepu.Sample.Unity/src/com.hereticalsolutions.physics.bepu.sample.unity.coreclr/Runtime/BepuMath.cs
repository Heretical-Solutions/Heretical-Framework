using System.Numerics;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    public static class BepuMath
    {
        public static Vector3 ToBepu(this UVector3 v) => new Vector3(v.x, v.y, v.z);
        public static UVector3 ToUnity(this Vector3 v) => new UVector3(v.X, v.Y, v.Z);

        public static Vector3 ToBepuNormalized(this UVector3 v)
        {
            var t = v;
            t.Normalize();
            return t.ToBepu();
        }

        public static Quaternion ToBepu(this UQuaternion q) => new Quaternion(q.x, q.y, q.z, q.w);
        public static UQuaternion ToUnity(this Quaternion q) => new UQuaternion(q.X, q.Y, q.Z, q.W);

        public static BepuPhysics.RigidPose ToPose(this UVector3 position, UQuaternion rotation)
            => new BepuPhysics.RigidPose(position.ToBepu(), rotation.ToBepu());

        public static BepuUtilities.BoundingBox ToBepu(this UnityEngine.Bounds b)
            => new BepuUtilities.BoundingBox(b.center.ToBepu() - b.extents.ToBepu(), b.center.ToBepu() + b.extents.ToBepu());
    }
}
