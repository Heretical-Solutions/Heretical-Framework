using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DisallowMultipleComponent]
    public sealed class JoltDistanceJoint : JoltJoint
    {
        public float minDistance;
        public float maxDistance = 2f;
        public float springFrequency;
        public float springDamping;

        protected override Constraint Build(JoltRigidBodyComponent a, JoltRigidBodyComponent b)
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
            return s.CreateConstraint(NativeBodyOf(a), NativeBodyOf(b));
        }
    }
}