using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DisallowMultipleComponent]
    public sealed class BepuBallSocketMotorJoint : BepuJoint
    {
        [Tooltip("Desired angular velocity of B relative to A, in A's local space.")]
        public UVector3 targetVelocityLocalA = new UVector3(0f, 4f, 0f);
        public float maximumTorque = 100f;

        protected override bool Add()
        {
            if (!TwoBodiesAvailable) return false;
            Handle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                new BallSocketMotor
                {
                    LocalOffsetB = OffsetB(connectedAnchor).ToBepu(),
                    TargetVelocityLocalA = targetVelocityLocalA.ToBepu(),
                    Settings = new MotorSettings(maximumTorque, 0f),
                });
            return true;
        }
    }
}
