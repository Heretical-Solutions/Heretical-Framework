using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltPointJoint : JoltJoint
    {
        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            return new PointConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
            }.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
        }
    }
}
