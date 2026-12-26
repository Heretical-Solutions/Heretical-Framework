using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltConeJoint : JoltJoint
    {
        public Vector3 twistAxis = Vector3.down;
        [Range(1f, 179f)] public float halfConeAngleDeg = 30f;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            return new ConeConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
                TwistAxis1 = V(DirA(twistAxis)),
                TwistAxis2 = V(DirB(twistAxis)),
                HalfConeAngle = halfConeAngleDeg * Mathf.Deg2Rad,
            }.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
        }
    }
}
