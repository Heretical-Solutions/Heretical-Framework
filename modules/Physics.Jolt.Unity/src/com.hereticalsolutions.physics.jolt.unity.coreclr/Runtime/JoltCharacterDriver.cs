using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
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
            if (GetKey(forward)) move += fwd;
            if (GetKey(backward)) move -= fwd;
            if (GetKey(right)) move += rgt;
            if (GetKey(left)) move -= rgt;

            if (move.sqrMagnitude > 1f) move.Normalize();
            if (GetKey(sprint)) move *= controller.sprintMultiplier;

            controller.Move(move);
            if (GetKeyDown(jump)) controller.Jump();
        }

        static bool GetKey(KeyCode key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(key);
#else
            return false;
#endif
        }

        static bool GetKeyDown(KeyCode key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
        }
    }
}