using System;
using BepuPhysics;
using BepuPhysics.Collidables;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;

namespace Heretical.Bepu
{
    public sealed class BepuTestShooter : MonoBehaviour
    {
        public float impulse = 60f;
        public KeyCode burstKey = KeyCode.B;
        public int burstCount = 12;
        public float projectileRadius = 0.25f;
        public float shootImpulse = 22f;

        void Update()
        {
            if (!BepuWorld.IsInitialized) return;
            if (BepuInput.GetMouseButtonDown(0)) ShoveUnderCursor();
            if (BepuInput.GetKeyDown(burstKey)) Burst();
        }

        void ShoveUnderCursor()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ScreenPointToRay(BepuInput.MousePosition());
            if (!BepuQueries.Raycast(ray, 200f, out var hit)) return;
            if (hit.Body == null) return;

            hit.Body.ApplyLinearImpulse(ray.direction * impulse * Mathf.Max(1f, hit.Body.ActualMass * 0.05f));
            Debug.Log("[Bepu] shoved '" + hit.Body.name + "' at " + hit.Point.ToString("F2") +
                      " (d=" + hit.Distance.ToString("F2") + ", normal " + hit.Normal.ToString("F2") + ")");
        }

        void Burst()
        {
            var cam = Camera.main;
            if (cam == null) return;
            for (int i = 0; i < burstCount; i++)
            {
                var go = new GameObject("BepuProjectile" + i);
                go.transform.position = cam.transform.position + cam.transform.forward * 0.8f;
                var body = go.AddComponent<BepuBody>();
                body.shape = new BepuShapeDef { kind = BepuShapeKind.Sphere, radius = projectileRadius };
                body.motionType = BepuMotionType.Dynamic;
                body.mass = 2f;
                body.friction = 0.4f;
                body.bounciness = 0.3f;
                var spread = new UVector3(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(-0.08f, 0.08f), 0f);
                body.initialLinearVelocity = (cam.transform.forward + spread).normalized * shootImpulse;

                var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                vis.name = "Visual";
                vis.transform.SetParent(go.transform, false);
                vis.transform.localScale = Vector3.one * projectileRadius * 2f;
                foreach (var c in vis.GetComponents<Collider>()) c.enabled = false;
            }
            Debug.Log("[Bepu] fired " + burstCount + " projectiles");
        }
    }
}
