using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltGearJoint : JoltJoint
    {
        public Vector3 hingeAxis1 = Vector3.up;
        public Vector3 hingeAxis2 = Vector3.up;
        public float ratio = 2f;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            return new GearConstraintSettings
            {
                Space = ConstraintSpace.LocalToBodyCOM,
                HingeAxis1 = V(DirA(hingeAxis1)),
                HingeAxis2 = V(DirB(hingeAxis2)),
                Ratio = ratio,
            }.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
        }
    }
}
