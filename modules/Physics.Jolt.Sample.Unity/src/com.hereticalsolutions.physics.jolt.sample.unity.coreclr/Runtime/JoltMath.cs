using System.Numerics;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;
using UMatrix4x4 = UnityEngine.Matrix4x4;
using UPlane = UnityEngine.Plane;

namespace Heretical.Jolt
{
    public static class JoltMath
    {
        public static Vector3 ToJolt(this UVector3 v) => new Vector3(v.x, v.y, v.z);

        public static UVector3 ToUnity(this Vector3 v) => new UVector3(v.X, v.Y, v.Z);

        public static Vector3 ToJoltNormalized(this UVector3 v)
        {
            var t = v;
            t.Normalize();
            return t.ToJolt();
        }

        public static Quaternion ToJolt(this UQuaternion q) => new Quaternion(q.x, q.y, q.z, q.w);

        public static UQuaternion ToUnity(this Quaternion q) => new UQuaternion(q.X, q.Y, q.Z, q.W);

        public static Matrix4x4 ToJolt(this UMatrix4x4 m)
        {
            return new Matrix4x4(
                m.m00, m.m01, m.m02, m.m03,
                m.m10, m.m11, m.m12, m.m13,
                m.m20, m.m21, m.m22, m.m23,
                m.m30, m.m31, m.m32, m.m33);
        }

        public static UMatrix4x4 ToUnity(this Matrix4x4 m)
        {
            var u = new UMatrix4x4();
            u.m00 = m.M11; u.m01 = m.M12; u.m02 = m.M13; u.m03 = m.M14;
            u.m10 = m.M21; u.m11 = m.M22; u.m12 = m.M23; u.m13 = m.M24;
            u.m20 = m.M31; u.m21 = m.M32; u.m22 = m.M33; u.m23 = m.M34;
            u.m30 = m.M41; u.m31 = m.M42; u.m32 = m.M43; u.m33 = m.M44;
            return u;
        }

        public static UPlane ToUnityPlane(this Vector3 normal, float distance) => new UPlane(normal.ToUnity(), distance);
    }
}
