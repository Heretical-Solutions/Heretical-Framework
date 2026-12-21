using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DisallowMultipleComponent]
    public sealed class JoltConeJoint : JoltJoint
    {
        public Vector3 twistAxis = Vector3.down;
        [Range(1f, 179f)] public float halfConeAngleDeg = 30f;

        protected override Constraint Build(JoltRigidBodyComponent a, JoltRigidBodyComponent b)
        {
            return new ConeConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
                TwistAxis1 = V(DirA(twistAxis)),
                TwistAxis2 = V(DirB(twistAxis)),
                HalfConeAngle = halfConeAngleDeg * Mathf.Deg2Rad,
            }.CreateConstraint(NativeBodyOf(a), NativeBodyOf(b));
        }
    }
}