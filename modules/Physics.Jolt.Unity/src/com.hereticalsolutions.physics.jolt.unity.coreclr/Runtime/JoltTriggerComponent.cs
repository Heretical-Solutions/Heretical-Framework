using System;
using System.Collections.Generic;
using HereticalSolutions.Physics.Jolt;
using UnityEngine;
using UnityEngine.Events;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public class JoltTriggerComponent : MonoBehaviour
    {
        [Header("Trigger Settings")]
        [SerializeField] private uint objectLayer = 0;
        [SerializeField] private bool triggerEnterEnabled = true;
        [SerializeField] private bool triggerStayEnabled = true;
        [SerializeField] private bool triggerExitEnabled = true;

        [Header("Events")]
        public UnityEvent<GameObject> OnTriggerEnterEvent;
        public UnityEvent<GameObject> OnTriggerStayEvent;
        public UnityEvent<GameObject> OnTriggerExitEvent;

        [Header("References")]
        [SerializeField] private JoltPhysicsScene physicsScene;

        private IJoltRigidBody triggerBody;
        private JoltColliderComponent colliderComponent;
        private HashSet<uint> currentOverlappingBodies = new HashSet<uint>();
        private HashSet<uint> previousOverlappingBodies = new HashSet<uint>();

        private void Start()
        {
            if (physicsScene == null)
                physicsScene = FindObjectOfType<JoltPhysicsScene>();

            colliderComponent = GetComponent<JoltColliderComponent>();
        }

        private void FixedUpdate()
        {
            if (physicsScene == null || !physicsScene.IsRunning || colliderComponent == null)
                return;

            DetectOverlaps();
        }

        private void DetectOverlaps()
        {
            previousOverlappingBodies.Clear();
            foreach (var id in currentOverlappingBodies)
                previousOverlappingBodies.Add(id);

            currentOverlappingBodies.Clear();

            uint[] results;
            bool hadHits = false;

            switch (colliderComponent.CurrentShapeType)
            {
                case JoltColliderShapeType.Sphere:
                    var sphereData = (SphereShapeData)colliderComponent.ShapeData;
                    hadHits = physicsScene.Engine.OverlapSphere(
                        JoltConversionHelpers.ToNumerics(sphereData.Center),
                        sphereData.Radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y, transform.lossyScale.z),
                        out results);
                    break;

                case JoltColliderShapeType.Box:
                    var boxData = (BoxShapeData)colliderComponent.ShapeData;
                    var scaledHalfExtent = JoltConversionHelpers.ToNumerics(
                        Vector3.Scale(boxData.HalfExtent, transform.lossyScale));
                    hadHits = physicsScene.Engine.OverlapBox(
                        JoltConversionHelpers.ToNumerics(boxData.Center),
                        scaledHalfExtent,
                        out results);
                    break;

                default:
                    return;
            }

            if (hadHits)
            {
                foreach (var bodyId in results)
                {
                    currentOverlappingBodies.Add(bodyId);
                }
            }

            if (triggerEnterEnabled)
            {
                foreach (var bodyId in currentOverlappingBodies)
                {
                    if (!previousOverlappingBodies.Contains(bodyId))
                    {
                        OnTriggerEnterEvent?.Invoke(gameObject);
                    }
                }
            }

            if (triggerStayEnabled)
            {
                foreach (var bodyId in currentOverlappingBodies)
                {
                    if (previousOverlappingBodies.Contains(bodyId))
                    {
                        OnTriggerStayEvent?.Invoke(gameObject);
                    }
                }
            }

            if (triggerExitEnabled)
            {
                foreach (var bodyId in previousOverlappingBodies)
                {
                    if (!currentOverlappingBodies.Contains(bodyId))
                    {
                        OnTriggerExitEvent?.Invoke(gameObject);
                    }
                }
            }
        }
    }
}
