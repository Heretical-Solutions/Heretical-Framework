using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DisallowMultipleComponent]
    public sealed class BepuPointJoint : BepuJoint
    {
        protected override bool Add()
        {
            if (!TwoBodiesAvailable) return false;
            Handle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                new BallSocket { LocalOffsetA = OffsetA(anchor).ToBepu(), LocalOffsetB = OffsetB(connectedAnchor).ToBepu(), SpringSettings = Spring });
            return true;
        }
    }
}
