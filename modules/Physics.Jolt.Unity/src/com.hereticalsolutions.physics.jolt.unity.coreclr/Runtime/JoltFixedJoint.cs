using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DisallowMultipleComponent]
    public sealed class JoltFixedJoint : JoltJoint
    {
        public bool autoDetectPoint = true;
        public Vector3 axisX = Vector3.right;
        public Vector3 axisY = Vector3.up;

        protected override Constraint Build(JoltRigidBodyComponent a, JoltRigidBodyComponent b)
        {
            var s = new FixedConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                AutoDetectPoint = autoDetectPoint,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
                AxisX1 = V(DirA(axisX)),
                AxisY1 = V(DirA(axisY)),
                AxisX2 = V(DirB(axisX)),
                AxisY2 = V(DirB(axisY)),
            };
            return s.CreateConstraint(NativeBodyOf(a), NativeBodyOf(b));
        }
    }
}