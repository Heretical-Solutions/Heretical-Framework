using System;
using BepuPhysics;
using BepuPhysics.Collidables;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;

namespace Heretical.Bepu
{
    public sealed class BepuSensorReporter : MonoBehaviour, IBepuContactListener
    {
        public bool logEnterExit = true;

        public int InsideCount { get; private set; }
        public bool IsTriggered => InsideCount > 0;

        public void OnBepuContactAdded(in BepuContact contact)
        {
            if (!contact.IsSensor) return;
            InsideCount++;
            if (logEnterExit)
                Debug.Log("[Bepu] '" + name + "' entered by " + (contact.Other != null ? contact.Other.name : "unknown body") +
                          " (point " + contact.ContactPoint.ToString("F2") + ")", gameObject);
        }

        public void OnBepuContactRemoved(in BepuContact contact)
        {
            if (!contact.IsSensor) return;
            InsideCount = Mathf.Max(0, InsideCount - 1);
            if (logEnterExit)
                Debug.Log("[Bepu] '" + name + "' exited by " + (contact.Other != null ? contact.Other.name : "unknown body"), gameObject);
        }
    }
}
