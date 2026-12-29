using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltSwingTwistJoint : JoltJoint
    {
        public Vector3 twistAxis = Vector3.down;
        public Vector3 planeAxis = Vector3.right;
        public SwingType swingType = SwingType.Cone;

        [Range(1f, 179f)] public float swingConeAngleDeg = 45f;
        [Range(1f, 179f)] public float planeConeAngleDeg = 30f;
        [Range(-180f, 180f)] public float twistMinDeg = -60f;
        [Range(-180f, 180f)] public float twistMaxDeg = 60f;
        public float maxFrictionTorque = 5f;

        public bool driveSwingMotor;
        public float swingMotorFrequency = 2f, swingMotorDamping = 1f, swingMotorTorqueLimit = 20f;
        public bool driveTwistMotor;
        public float twistMotorFrequency = 2f, twistMotorDamping = 1f, twistMotorTorqueLimit = 20f;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            var s = new SwingTwistConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Position1 = V(WorldA(anchor)),
                Position2 = V(WorldB(connectedAnchor)),
                TwistAxis1 = V(DirA(twistAxis)),
                TwistAxis2 = V(DirB(twistAxis)),
                PlaneAxis1 = V(DirA(planeAxis)),
                PlaneAxis2 = V(DirB(planeAxis)),
                SwingType = swingType,
                NormalHalfConeAngle = swingConeAngleDeg * Mathf.Deg2Rad,
                PlaneHalfConeAngle = planeConeAngleDeg * Mathf.Deg2Rad,
                TwistMinAngle = twistMinDeg * Mathf.Deg2Rad,
                TwistMaxAngle = twistMaxDeg * Mathf.Deg2Rad,
                MaxFrictionTorque = maxFrictionTorque,
            };

            s.SwingMotorSettings = Motor(swingMotorFrequency, swingMotorDamping, 0f, driveSwingMotor ? swingMotorTorqueLimit : 0f);
            s.TwistMotorSettings = Motor(twistMotorFrequency, twistMotorDamping, 0f, driveTwistMotor ? twistMotorTorqueLimit : 0f);
            return s.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
        }
    }
}
