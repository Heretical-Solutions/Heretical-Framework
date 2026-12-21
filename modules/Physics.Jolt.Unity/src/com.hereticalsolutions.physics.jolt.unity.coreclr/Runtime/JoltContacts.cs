using JoltPhysicsSharp;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public struct JoltContact
    {
        public BodyID Self;
        public BodyID Other;
        public Vector3 WorldNormal;
        public float PenetrationDepth;
        public Vector3[] ContactPoints;
        public bool IsSensor;
        public float CombinedFriction;
        public float CombinedRestitution;
    }

    public interface IJoltContactListener
    {
        void OnJoltContactAdded(in JoltContact contact);
        void OnJoltContactRemoved(in JoltContact contact);
    }
}