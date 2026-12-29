using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DisallowMultipleComponent]
    public sealed class BepuSpringJoint : BepuJoint
    {
        [Tooltip("Distance between the two centers of mass that the spring pulls toward.")]
        public float targetDistance = 1.5f;

        protected override bool Add()
        {
            if (!TwoBodiesAvailable) return false;
            Handle = World.Solver.Add(BodyA.BodyHandle.Value, BodyB.BodyHandle.Value,
                new CenterDistanceConstraint(targetDistance, Spring));
            return true;
        }
    }
}
