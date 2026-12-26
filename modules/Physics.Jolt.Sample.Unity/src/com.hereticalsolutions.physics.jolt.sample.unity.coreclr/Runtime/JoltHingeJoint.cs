using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltHingeJoint : JoltJoint
    {
        public Vector3 hingeAxis = Vector3.up;
        public Vector3 normalAxis = Vector3.right;

        [Range(-360f, 360f)] public float minAngleDeg;
        [Range(-360f, 360f)] public float maxAngleDeg;
        public bool useLimits = true;

        public float limitSpringFrequency;
        public float limitSpringDamping;
        public float maxFrictionTorque = 5f;

        public bool driveMotor;
        public float targetAngularVelocity;
        public bool positionDrive;
        public float targetAngleDeg;
        public float motorFrequency = 2f;
        public float motorDamping = 1f;
        public float motorTorqueLimit = 100f;

        HingeConstraint hinge;

        public float CurrentAngle => hinge != null ? hinge.CurrentAngle * Mathf.Rad2Deg : 0f;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            var p1 = WorldA(anchor);
            var s = new HingeConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = V(p1),
                Point2 = V(WorldB(connectedAnchor)),
                HingeAxis1 = V(DirA(hingeAxis)),
                HingeAxis2 = V(DirB(hingeAxis)),
                NormalAxis1 = V(DirA(normalAxis)),
                NormalAxis2 = V(DirB(normalAxis)),
                MaxFrictionTorque = maxFrictionTorque,
            };

            if (useLimits)
            {
                s.LimitsMin = minAngleDeg * Mathf.Deg2Rad;
                s.LimitsMax = maxAngleDeg * Mathf.Deg2Rad;
                if (limitSpringFrequency > 0f) s.LimitsSpringSettings = Spring(limitSpringFrequency, limitSpringDamping);
            }
            else
            {
                s.LimitsMin = -Mathf.PI;
                s.LimitsMax = Mathf.PI;
            }

            s.MotorSettings = Motor(motorFrequency, motorDamping, 0f, motorTorqueLimit);
            hinge = (HingeConstraint)s.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
            return hinge;
        }

        public override void TryRealize()
        {
            base.TryRealize();
            if (!IsRealized || !driveMotor) return;
            hinge.MotorState = positionDrive ? MotorState.Position : MotorState.Velocity;
            if (positionDrive) hinge.TargetAngle = targetAngleDeg * Mathf.Deg2Rad;
            else hinge.TargetAngularVelocity = targetAngularVelocity;
        }

        public void SetMotorTarget(float valueDegrees)
        {
            if (hinge == null) return;
            if (positionDrive) hinge.TargetAngle = valueDegrees * Mathf.Deg2Rad;
            else hinge.TargetAngularVelocity = valueDegrees;
        }

        public void SetMotorEnabled(bool on)
        {
            if (hinge != null) hinge.MotorState = on ? (positionDrive ? MotorState.Position : MotorState.Velocity) : MotorState.Off;
        }
    }
}
