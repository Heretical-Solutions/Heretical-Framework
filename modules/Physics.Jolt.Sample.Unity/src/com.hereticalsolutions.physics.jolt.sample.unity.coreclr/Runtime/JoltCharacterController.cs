using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JPlane = System.Numerics.Plane;

namespace Heretical.Jolt
{
    [DefaultExecutionOrder(-90)]
    public sealed class JoltCharacterController : MonoBehaviour, IJoltCharacter
    {
        public float radius = 0.3f;
        [Tooltip("Half height of the cylindrical section. Total capsule height = 2*halfHeight + 2*radius.")]
        public float halfHeight = 0.9f;
        public float mass = 70f;
        public float maxStrength = 1000f;
        [Range(0f, 89f)] public float maxSlopeAngleDeg = 45f;
        public float characterPadding = 0.1f;
        public float penetrationRecoverySpeed = 1f;
        public JoltObjectLayer layer = JoltObjectLayer.Dynamic;

        public float walkSpeed = 4f;
        public float sprintMultiplier = 1.6f;
        public float airControl = 0.3f;
        public float jumpHeight = 1.2f;
        public float gravity = -9.81f;
        public float terminalVelocity = -50f;

        public bool useStairs;
        public float maxStepHeight = 0.5f;
        public float minStepHeight = 0.2f;

        CharacterVirtual character;
        Shape capsuleShape;
        JoltWorld world;
        Vector3 velocity;
        Vector3 pendingInput;
        bool jumpQueued;

        public bool IsGrounded => character != null && character.GroundState == GroundState.OnGround;
        public bool IsSupported => character != null && character.IsSupported;
        public bool IsOnSteepSlope => character != null && character.GroundState == GroundState.OnSteepGround;
        public Vector3 GroundNormal => character == null ? Vector3.up : character.GroundNormal.ToUnity();
        public Vector3 GroundVelocity => character == null ? Vector3.zero : character.GroundVelocity.ToUnity();
        public Vector3 Velocity => velocity;
        public CharacterID Id => character == null ? default : character.ID;
        public int ActiveContactCount => character == null ? 0 : character.GetNumActiveContacts();

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Create();
        }

        void OnDisable() => DestroyJoltCharacter();

        public void Create()
        {
            if (character != null) return;
            world = JoltWorld.Ensure();
            if (world == null || !JoltWorld.IsInitialized) return;

            capsuleShape = new CapsuleShapeSettings(halfHeight, radius).Create();
            if (capsuleShape == null || capsuleShape.Handle == 0)
            {
                Debug.LogError("[Jolt] Character capsule shape creation failed for '" + name + "'.", this);
                return;
            }

            var settings = new CharacterVirtualSettings
            {
                Shape = capsuleShape,
                Mass = mass,
                MaxStrength = maxStrength,
                Up = Vector3.up.ToJolt(),
                SupportingVolume = new JPlane(Vector3.up.ToJoltNormalized(), characterPadding),
                MaxSlopeAngle = maxSlopeAngleDeg * Mathf.Deg2Rad,
                CharacterPadding = characterPadding,
                PenetrationRecoverySpeed = penetrationRecoverySpeed,
                InnerBodyShape = capsuleShape,
                InnerBodyLayer = layer.ToJolt(),
            };

            character = new CharacterVirtual(settings, transform.position.ToJolt(), transform.rotation.ToJolt(), 0UL, world.System);
            if (character == null)
            {
                Debug.LogError("[Jolt] CharacterVirtual creation failed for '" + name + "'.", this);
                var s = capsuleShape; capsuleShape = null; s?.Dispose();
                return;
            }

            // The constructor hands joltc a pointer to the binding's managed static procs
            // struct (pinned only for that call) and arms a per-instance contact listener whose
            // callbacks would dispatch on whichever thread solves the character's contacts.
            // Detach the listener and re-pin the proc global so neither can dangle or cross.
            if (!JoltNative.NeutralizeCharacterListener(character) || !JoltNative.StabilizeProcGlobals())
            {
                Debug.LogError("[Jolt] Character proc/listener hardening failed for '" + name + "'; disposing.", this);
                character.Dispose();
                character = null;
                var s2 = capsuleShape; capsuleShape = null; s2?.Dispose();
                return;
            }

            velocity = Vector3.zero;
            world.RegisterCharacter(this);
        }

        public void DestroyJoltCharacter()
        {
            if (world != null) world.UnregisterCharacter(this);
            character?.Dispose();
            character = null;
            var s = capsuleShape;
            capsuleShape = null;
            s?.Dispose();
        }

        public void Move(Vector3 worldSpaceInput) => pendingInput = worldSpaceInput;

        public void Jump() => jumpQueued = true;

        public void Teleport(Vector3 position, Quaternion? rotation = null)
        {
            if (character == null) return;
            var r = rotation ?? transform.rotation;
            character.Position = position.ToJolt();
            character.Rotation = r.ToJolt();
            transform.SetPositionAndRotation(position, r);
            velocity = Vector3.zero;
            character.RefreshContacts(layer.ToJolt(), world.System);
        }

        void IJoltCharacter.JoltCharacterUpdate(float dt)
        {
            if (character == null) return;

            var input = pendingInput;
            pendingInput = Vector3.zero;

            float control = IsSupported ? 1f : Mathf.Clamp(airControl, 0f, 1f);
            var desired = new Vector3(input.x, 0f, input.z) * walkSpeed * control;

            velocity.x = desired.x;
            velocity.z = desired.z;

            velocity.y += gravity * dt;
            if (velocity.y < terminalVelocity) velocity.y = terminalVelocity;

            if (IsSupported && velocity.y < 0f) velocity.y = 0f;

            if (jumpQueued)
            {
                jumpQueued = false;
                if (IsSupported) velocity.y = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
            }

            character.LinearVelocity = velocity.ToJolt();

            if (useStairs && IsSupported)
            {
                var eus = new ExtendedUpdateSettings
                {
                    StickToFloorStepDown = new JVector3(0f, -0.5f * dt * 60f, 0f),
                    WalkStairsStepUp = new JVector3(0f, maxStepHeight, 0f),
                    WalkStairsMinStepForward = minStepHeight,
                    WalkStairsStepForwardTest = 0.15f,
                    WalkStairsCosAngleForwardContact = Mathf.Cos(75f * Mathf.Deg2Rad),
                    WalkStairsStepDownExtra = new JVector3(0f, -0.5f * dt * 60f, 0f),
                };
                character.ExtendedUpdate(dt, eus, layer.ToJolt(), world.System);
            }
            else
            {
                character.Update(dt, layer.ToJolt(), world.System);
            }

            velocity = character.LinearVelocity.ToUnity();

            var p = character.Position.ToUnity();
            var q = character.Rotation.ToUnity();
            if ((p - transform.position).sqrMagnitude > 1e-12f || Quaternion.Dot(q, transform.rotation) < 0.999999f)
                transform.SetPositionAndRotation(p, q);
        }

        public bool CanWalkStairs(Vector3 linearVelocity) => character != null && character.CanWalkStairs(linearVelocity.ToJolt());

        public Vector3 CancelVelocityOnSteepSlopes(Vector3 desired) =>
            character == null ? desired : character.CancelVelocityTowardsSteepSlopes(desired.ToJolt()).ToUnity();

        void OnDrawGizmosSelected()
        {
            Gizmos.color = IsGrounded ? Color.green : Color.blue;
            var c = transform.position + Vector3.up * (halfHeight + radius) * 0.5f;
            Gizmos.DrawWireSphere(c, radius);
            Gizmos.DrawLine(c - Vector3.up * halfHeight, c + Vector3.up * halfHeight);
        }
    }
}
