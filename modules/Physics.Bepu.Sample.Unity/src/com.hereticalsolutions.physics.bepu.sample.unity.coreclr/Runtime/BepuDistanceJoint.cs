using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DisallowMultipleComponent]
    public sealed class BepuDistanceJoint : BepuJoint
    {
        public float minDistance;
        public float maxDistance = 2f;

        protected override bool Add()
        {
            if (!TwoBodiesAvailable) return false;
            Handle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                new DistanceLimit
                {
                    LocalOffsetA = OffsetA(anchor).ToBepu(),
                    LocalOffsetB = OffsetB(connectedAnchor).ToBepu(),
                    MinimumDistance = minDistance,
                    MaximumDistance = maxDistance,
                    SpringSettings = Spring,
                });
            return true;
        }
    }
}
