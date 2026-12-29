using System;
using BepuPhysics;
using BepuPhysics.Collidables;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;

namespace Heretical.Bepu
{
    // Bepu ships no character controller in the library - the demo project's CharacterMotionConstraint
    // is generated from a .tt template and is demo code. This is the query-driven equivalent: a
    // capsule body, ground probes through BepuQueries, and velocity targeting against the body.
    [DefaultExecutionOrder(-90)]
    [RequireComponent(typeof(BepuBody))]
    public sealed class BepuCharacterController : MonoBehaviour
    {
        public float radius = 0.3f;
        public float totalHeight = 1.7f;
        public float walkSpeed = 4.5f;
        public float sprintMultiplier = 1.6f;
        public float jumpHeight = 1.4f;
        public float groundProbeDistance = 0.35f;
        public float airControl = 0.3f;
        public KeyCode forward = KeyCode.W;
        public KeyCode backward = KeyCode.S;
        public KeyCode left = KeyCode.A;
        public KeyCode right = KeyCode.D;
        public KeyCode jump = KeyCode.Space;
        public KeyCode sprint = KeyCode.LeftShift;

        public BepuBody Body { get; private set; }
        public bool IsGrounded { get; private set; }
        public UVector3 GroundNormal { get; private set; } = UVector3.up;

        UVector3 horizontal;
        bool jumpQueued;

        void Awake()
        {
            Body = GetComponent<BepuBody>();
            Body.motionType = BepuMotionType.Dynamic;
            Body.gravityScale = 1f;
            Body.shape = new BepuShapeDef
            {
                kind = BepuShapeKind.Capsule,
                radius = radius,
                length = Mathf.Max(0.01f, totalHeight - 2f * radius),
            };
            Body.friction = 0f;
            Body.bounciness = 0f;
        }

        public void Move(UVector3 worldSpaceInput) => horizontal = worldSpaceInput;
        public void Jump() => jumpQueued = true;

        void FixedUpdate()
        {
            if (Body == null || !Body.HasBepuBody) return;

            var probe = transform.position + UVector3.up * (radius + 0.02f);
            IsGrounded = BepuQueries.Raycast(probe, -UVector3.up, groundProbeDistance + radius, out var hit);
            GroundNormal = IsGrounded ? hit.Normal : UVector3.up;

            var control = IsGrounded ? 1f : Mathf.Clamp(airControl, 0f, 1f);
            var target = new UVector3(horizontal.x, 0f, horizontal.z) * walkSpeed * control;

            var v = Body.LinearVelocity;
            v.x = target.x;
            v.z = target.z;
            if (IsGrounded && v.y < 0f) v.y = 0f;
            if (jumpQueued)
            {
                jumpQueued = false;
                if (IsGrounded) v.y = Mathf.Sqrt(2f * 9.81f * jumpHeight);
            }
            Body.LinearVelocity = v;
        }

        void Update()
        {
            var cam = Camera.main;
            var fwd = cam != null ? cam.transform.forward : transform.forward;
            var rgt = cam != null ? cam.transform.right : transform.right;
            fwd.y = 0f; fwd.Normalize();
            rgt.y = 0f; rgt.Normalize();

            var move = UVector3.zero;
            if (BepuInput.GetKey(forward)) move += fwd;
            if (BepuInput.GetKey(backward)) move -= fwd;
            if (BepuInput.GetKey(right)) move += rgt;
            if (BepuInput.GetKey(left)) move -= rgt;
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (BepuInput.GetKey(sprint)) move *= sprintMultiplier;

            Move(move);
            if (BepuInput.GetKeyDown(jump)) Jump();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = IsGrounded ? Color.green : Color.blue;
            var c = transform.position + UVector3.up * (radius + Mathf.Max(0f, totalHeight - 2f * radius) * 0.5f);
            Gizmos.DrawWireSphere(c, radius);
        }
    }
}
