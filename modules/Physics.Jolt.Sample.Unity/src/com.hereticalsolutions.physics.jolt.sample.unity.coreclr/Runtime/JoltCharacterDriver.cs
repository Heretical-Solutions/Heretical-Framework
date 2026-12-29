using System;
using JoltPhysicsSharp;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Heretical.Jolt
{
    public sealed class JoltCharacterDriver : MonoBehaviour
    {
        public JoltCharacterController controller;
        public KeyCode forward = KeyCode.W;
        public KeyCode backward = KeyCode.S;
        public KeyCode left = KeyCode.A;
        public KeyCode right = KeyCode.D;
        public KeyCode jump = KeyCode.Space;
        public KeyCode sprint = KeyCode.LeftShift;

        void Update()
        {
            if (controller == null) return;

            var cam = Camera.main;
            var fwd = cam != null ? cam.transform.forward : transform.forward;
            var rgt = cam != null ? cam.transform.right : transform.right;
            fwd.y = 0f; fwd.Normalize();
            rgt.y = 0f; rgt.Normalize();

            var move = Vector3.zero;
            if (JoltInput.GetKey(forward)) move += fwd;
            if (JoltInput.GetKey(backward)) move -= fwd;
            if (JoltInput.GetKey(right)) move += rgt;
            if (JoltInput.GetKey(left)) move -= rgt;

            if (move.sqrMagnitude > 1f) move.Normalize();
            if (JoltInput.GetKey(sprint)) move *= controller.sprintMultiplier;

            controller.Move(move);
            if (JoltInput.GetKeyDown(jump)) controller.Jump();
        }
    }
}
