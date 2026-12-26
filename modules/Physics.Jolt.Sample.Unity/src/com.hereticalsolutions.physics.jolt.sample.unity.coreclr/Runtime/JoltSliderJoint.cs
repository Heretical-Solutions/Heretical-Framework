using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltSliderJoint : JoltJoint
    {
        public Vector3 sliderAxis = Vector3.forward;
        public Vector3 normalAxis = Vector3.right;
        public bool autoDetectPoint = true;

        public bool useLimits = true;
        public float minDistance = -1f;
        public float maxDistance = 1f;
        public float limitSpringFrequency;
        public float limitSpringDamping;
        public float maxFrictionForce = 5f;

        public bool driveMotor;
        public float targetVelocity;
        public bool positionDrive;
        public float targetPosition;
        public float motorFrequency = 2f;
        public float motorDamping = 1f;
        public float motorForceLimit = 50f;

        SliderConstraint slider;

        public float CurrentPosition => slider != null ? slider.CurrentPosition : 0f;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            var s = new SliderConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                AutoDetectPoint = autoDetectPoint,
                Point1 = V(WorldA(anchor)),
                Point2 = V(WorldB(connectedAnchor)),
                SliderAxis1 = V(DirA(sliderAxis)),
                SliderAxis2 = V(DirB(sliderAxis)),
                NormalAxis1 = V(DirA(normalAxis)),
                NormalAxis2 = V(DirB(normalAxis)),
                MaxFrictionForce = maxFrictionForce,
            };

            if (useLimits)
            {
                s.LimitsMin = minDistance;
                s.LimitsMax = maxDistance;
                if (limitSpringFrequency > 0f) s.LimitsSpringSettings = Spring(limitSpringFrequency, limitSpringDamping);
            }
            else
            {
                s.LimitsMin = -1e6f;
                s.LimitsMax = 1e6f;
            }

            s.MotorSettings = Motor(motorFrequency, motorDamping, motorForceLimit, 0f);
            slider = (SliderConstraint)s.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
            return slider;
        }

        public override void TryRealize()
        {
            base.TryRealize();
            if (!IsRealized || !driveMotor) return;
            slider.MotorState = positionDrive ? MotorState.Position : MotorState.Velocity;
            if (positionDrive) slider.TargetPosition = targetPosition;
            else slider.TargetVelocity = targetVelocity;
        }

        public void SetMotorEnabled(bool on)
        {
            if (slider != null) slider.MotorState = on ? (positionDrive ? MotorState.Position : MotorState.Velocity) : MotorState.Off;
        }
    }
}
