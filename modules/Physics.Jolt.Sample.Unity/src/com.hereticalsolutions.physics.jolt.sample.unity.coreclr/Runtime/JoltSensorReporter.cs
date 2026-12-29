using System;
using JoltPhysicsSharp;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Heretical.Jolt
{
    public sealed class JoltSensorReporter : MonoBehaviour, IJoltContactListener
    {
        public bool logEnterExit = true;

        public int InsideCount { get; private set; }
        public bool IsTriggered => InsideCount > 0;

        public void OnJoltContactAdded(in JoltContact contact)
        {
            if (!contact.IsSensor) return;
            InsideCount++;
            if (logEnterExit)
                Debug.Log("[Jolt] '" + name + "' entered by " + (contact.Other != null ? contact.Other.name : "unknown body") +
                          " (depth " + contact.PenetrationDepth.ToString("F4") + ", points " + contact.ContactPoints.Length + ")", gameObject);
        }

        public void OnJoltContactRemoved(in JoltContact contact)
        {
            if (!contact.IsSensor) return;
            InsideCount = Mathf.Max(0, InsideCount - 1);
            if (logEnterExit)
                Debug.Log("[Jolt] '" + name + "' exited by " + (contact.Other != null ? contact.Other.name : "unknown body"), gameObject);
        }
    }
}
