using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltDistanceJoint : JoltJoint
    {
        public float minDistance;
        public float maxDistance = 2f;
        public float springFrequency;
        public float springDamping;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            var s = new DistanceConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
                MinDistance = minDistance,
                MaxDistance = maxDistance,
            };
            if (springFrequency > 0f) s.LimitsSpringSettings = Spring(springFrequency, springDamping);
            return s.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
        }
    }
}
