using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DisallowMultipleComponent]
    public sealed class JoltPointJoint : JoltJoint
    {
        protected override Constraint Build(JoltRigidBodyComponent a, JoltRigidBodyComponent b)
        {
            return new PointConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
            }.CreateConstraint(NativeBodyOf(a), NativeBodyOf(b));
        }
    }
}