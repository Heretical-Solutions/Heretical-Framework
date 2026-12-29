using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DisallowMultipleComponent]
    public sealed class BepuSliderJoint : BepuJoint
    {
        public UVector3 sliderAxis = UVector3.forward;
        public float minOffset = -1f;
        public float maxOffset = 1f;
        public bool drive;
        public float targetVelocity;
        public float maximumForce = 200f;

        protected override bool Add()
        {
            if (!TwoBodiesAvailable) return false;
            Handle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                new LinearAxisLimit
                {
                    LocalOffsetA = OffsetA(anchor).ToBepu(),
                    LocalOffsetB = OffsetB(connectedAnchor).ToBepu(),
                    LocalAxis = AxisA(sliderAxis).ToBepu(),
                    MinimumOffset = minOffset,
                    MaximumOffset = maxOffset,
                    SpringSettings = Spring,
                });
            return true;
        }

        public ConstraintHandle? MotorHandle { get; private set; }
        bool motorAdded;

        protected override void OnRealized()
        {
            if (!drive) return;
            SetMotor(true);
        }

        public void SetMotor(bool on)
        {
            if (World == null || !BepuWorld.IsInitialized) return;
            if (on && !motorAdded && TwoBodiesAvailable)
            {
                MotorHandle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                    new LinearAxisMotor
                    {
                        LocalOffsetA = OffsetA(anchor).ToBepu(),
                        LocalOffsetB = OffsetB(connectedAnchor).ToBepu(),
                        LocalAxis = AxisA(sliderAxis).ToBepu(),
                        TargetVelocity = targetVelocity,
                        Settings = new MotorSettings(maximumForce, 0f),
                    });
                motorAdded = true;
            }
            else if (!on && motorAdded && MotorHandle.HasValue)
            {
                if (World != null && BepuWorld.IsInitialized && World.Solver.ConstraintExists(MotorHandle.Value))
                    World.Solver.Remove(MotorHandle.Value);
                MotorHandle = null;
                motorAdded = false;
            }
        }

        protected override void OnDisable()
        {
            if (motorAdded && MotorHandle.HasValue && World != null && BepuWorld.IsInitialized
                && World.Solver.ConstraintExists(MotorHandle.Value))
                World.Solver.Remove(MotorHandle.Value);
            motorAdded = false;
            MotorHandle = null;
            base.OnDisable();
        }
    }
}
