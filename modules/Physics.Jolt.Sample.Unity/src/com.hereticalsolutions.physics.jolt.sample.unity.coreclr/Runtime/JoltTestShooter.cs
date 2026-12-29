using System;
using JoltPhysicsSharp;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Heretical.Jolt
{
    public sealed class JoltTestShooter : MonoBehaviour
    {
        public float impulse = 60f;
        public KeyCode burstKey = KeyCode.B;
        public int burstCount = 12;
        public float projectileRadius = 0.25f;
        public float shootImpulse = 22f;

        void Update()
        {
            if (!JoltWorld.IsInitialized) return;

            if (JoltInput.GetMouseButtonDown(0))
                ShoveUnderCursor();

            if (JoltInput.GetKeyDown(burstKey))
                Burst();
        }

        void ShoveUnderCursor()
        {
            var cam = Camera.main;
            if (cam == null) return;

            var ray = cam.ScreenPointToRay(JoltInput.MousePosition());
            if (!JoltQueries.Raycast(ray, 200f, out var hit)) return;
            if (hit.Body == null) return;

            hit.Body.AddImpulse(ray.direction * impulse * Mathf.Max(1f, hit.Body.Mass * 0.05f));
            Debug.Log("[Jolt] shoved '" + hit.Body.name + "' at " + hit.Point.ToString("F2") +
                      " (d=" + hit.Distance.ToString("F2") + ", normal " + hit.Normal.ToString("F2") + ")");
        }

        void Burst()
        {
            var cam = Camera.main;
            if (cam == null) return;

            for (int i = 0; i < burstCount; i++)
            {
                var go = new GameObject("Projectile" + i);
                go.transform.position = cam.transform.position + cam.transform.forward * 0.8f;
                var body = go.AddComponent<JoltBody>();
                body.shape = new JoltShapeDef { kind = JoltShapeKind.Sphere, radius = projectileRadius };
                body.motionType = MotionType.Dynamic;
                body.layer = JoltObjectLayer.Dynamic;
                body.mass = 2f;
                body.restitution = 0.3f;
                body.friction = 0.4f;
                body.useContinuousCollision = true;

                var spread = new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(-0.08f, 0.08f), 0f);
                body.initialLinearVelocity = (cam.transform.forward + spread).normalized * shootImpulse;

                var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                vis.name = "Visual";
                vis.transform.SetParent(go.transform, false);
                vis.transform.localScale = Vector3.one * projectileRadius * 2f;
                foreach (var c in vis.GetComponents<Collider>()) c.enabled = false;
            }
            Debug.Log("[Jolt] fired " + burstCount + " projectiles");
        }
    }
}
