using UnityEngine;
using UNVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;
using SNVector3 = System.Numerics.Vector3;
using SNQuaternion = System.Numerics.Quaternion;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public static class JoltConversionHelpers
    {
        public static UNVector3 ToUnity(SNVector3 v)
        {
            return new UNVector3(v.X, v.Y, v.Z);
        }

        public static SNVector3 ToNumerics(UNVector3 v)
        {
            return new SNVector3(v.x, v.y, v.z);
        }

        public static UQuaternion ToUnity(SNQuaternion q)
        {
            return new UQuaternion(q.X, q.Y, q.Z, q.W);
        }

        public static SNQuaternion ToNumerics(UQuaternion q)
        {
            return new SNQuaternion(q.x, q.y, q.z, q.w);
        }
    }
}
