using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DisallowMultipleComponent]
    public sealed class JoltGearJoint : JoltJoint
    {
        public Vector3 hingeAxis1 = Vector3.up;
        public Vector3 hingeAxis2 = Vector3.up;
        public float ratio = 2f;

        protected override Constraint Build(JoltRigidBodyComponent a, JoltRigidBodyComponent b)
        {
            return new GearConstraintSettings
            {
                Space = ConstraintSpace.LocalToBodyCOM,
                HingeAxis1 = V(DirA(hingeAxis1)),
                HingeAxis2 = V(DirB(hingeAxis2)),
                Ratio = ratio,
            }.CreateConstraint(NativeBodyOf(a), NativeBodyOf(b));
        }
    }
}