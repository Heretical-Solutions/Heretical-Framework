using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DisallowMultipleComponent]
    public sealed class BepuHingeJoint : BepuJoint
    {
        public UVector3 hingeAxis = UVector3.up;
        [Tooltip("Optional twist servo target; when nonzero the hinge is driven to this relative rotation.")]
        public bool drive;
        public float targetAngularVelocity;
        public float maximumTorque = 100f;

        protected override bool Add()
        {
            if (!TwoBodiesAvailable) return false;
            Handle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                new Hinge
                {
                    LocalOffsetA = OffsetA(anchor).ToBepu(),
                    LocalOffsetB = OffsetB(connectedAnchor).ToBepu(),
                    LocalHingeAxisA = AxisA(hingeAxis).ToBepu(),
                    LocalHingeAxisB = AxisB(hingeAxis).ToBepu(),
                    SpringSettings = Spring,
                });
            return true;
        }

        public ConstraintHandle? MotorHandle { get; private set; }
        bool motorAdded;

        protected override void OnRealized()
        {
            if (drive) SetMotor(true, targetAngularVelocity, maximumTorque);
        }

        public void SetMotor(bool on, float targetVelocity = 0f, float maxTorque = 100f)
        {
            if (!BepuWorld.IsInitialized) return;
            if (on && !motorAdded && TwoBodiesAvailable)
            {
                MotorHandle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                    new AngularAxisMotor { LocalAxisA = AxisA(hingeAxis).ToBepu(), TargetVelocity = targetVelocity, Settings = new MotorSettings(maxTorque, 0f) });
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
