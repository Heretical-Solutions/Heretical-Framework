using System;
using System.Reflection;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JPlane = System.Numerics.Plane;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DefaultExecutionOrder(-90)]
    public sealed class JoltCharacterController : MonoBehaviour
    {
        public float radius = 0.3f;
        [Tooltip("Half height of the cylindrical section. Total capsule height = 2*halfHeight + 2*radius.")]
        public float halfHeight = 0.9f;
        public float mass = 70f;
        public float maxStrength = 1000f;
        [Range(0f, 89f)] public float maxSlopeAngleDeg = 45f;
        public float characterPadding = 0.1f;
        public float penetrationRecoverySpeed = 1f;
        public uint objectLayer = 0;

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
        JoltPhysicsScene scene;
        Vector3 velocity;
        Vector3 pendingInput;
        bool jumpQueued;

        public bool IsGrounded => character != null && character.GroundState == GroundState.OnGround;
        public bool IsSupported => character != null && character.IsSupported;
        public bool IsOnSteepSlope => character != null && character.GroundState == GroundState.OnSteepGround;
        public Vector3 GroundNormal => character == null ? Vector3.up : JoltConversionHelpers.ToUnity(character.GroundNormal);
        public Vector3 GroundVelocity => character == null ? Vector3.zero : JoltConversionHelpers.ToUnity(character.GroundVelocity);
        public Vector3 Velocity => velocity;
        public CharacterID Id => character == null ? default : character.ID;
        public int ActiveContactCount => character == null ? 0 : character.GetNumActiveContacts();

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Create();
        }

        void OnDisable() => DestroyJoltCharacter();

        void FixedUpdate()
        {
            if (character == null) return;
            if (scene == null || !scene.IsRunning) return;

            var dt = Time.fixedDeltaTime;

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

            character.LinearVelocity = JoltConversionHelpers.ToNumerics(velocity);

            var layer = new ObjectLayer(objectLayer);
            var system = scene.Engine.NativeSystem;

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
                character.ExtendedUpdate(dt, eus, layer, system);
            }
            else
            {
                character.Update(dt, layer, system);
            }

            velocity = JoltConversionHelpers.ToUnity(character.LinearVelocity);

            var p = JoltConversionHelpers.ToUnity(character.Position);
            var q = JoltConversionHelpers.ToUnity(character.Rotation);
            if ((p - transform.position).sqrMagnitude > 1e-12f || Quaternion.Dot(q, transform.rotation) < 0.999999f)
                transform.SetPositionAndRotation(p, q);
        }

        public void Create()
        {
            if (character != null) return;

            if (scene == null) scene = FindObjectOfType<JoltPhysicsScene>();
            if (scene == null || !scene.IsRunning || scene.Engine.NativeSystem == null) return;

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
                Up = JoltConversionHelpers.ToNumerics(Vector3.up),
                SupportingVolume = new JPlane(JoltConversionHelpers.ToNumerics(Vector3.up), characterPadding),
                MaxSlopeAngle = maxSlopeAngleDeg * Mathf.Deg2Rad,
                CharacterPadding = characterPadding,
                PenetrationRecoverySpeed = penetrationRecoverySpeed,
                InnerBodyShape = capsuleShape,
                InnerBodyLayer = new ObjectLayer(objectLayer),
            };

            character = new CharacterVirtual(settings, JoltConversionHelpers.ToNumerics(transform.position), JoltConversionHelpers.ToNumerics(transform.rotation), 0UL, scene.Engine.NativeSystem);
            if (character == null)
            {
                Debug.LogError("[Jolt] CharacterVirtual creation failed for '" + name + "'.", this);
                var s = capsuleShape; capsuleShape = null; s?.Dispose();
                return;
            }

            // The CharacterVirtual constructor arms a per-instance contact listener whose
            // callbacks would dispatch on whichever thread solves the character's contacts;
            // a cross-thread managed dispatch hard-crashes the Unity editor's hosted CoreCLR.
            // Detach the listener so no managed dispatch happens for it — the synchronous
            // state (IsSupported/GroundState/GroundNormal/GetNumActiveContacts) is unaffected.
            if (!NeutralizeCharacterListener(character))
            {
                Debug.LogError("[Jolt] Character listener neutralization failed for '" + name + "'; disposing.", this);
                character.Dispose();
                character = null;
                var s = capsuleShape; capsuleShape = null; s?.Dispose();
                return;
            }

            velocity = Vector3.zero;
        }

        public void DestroyJoltCharacter()
        {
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
            character.Position = JoltConversionHelpers.ToNumerics(position);
            character.Rotation = JoltConversionHelpers.ToNumerics(r);
            transform.SetPositionAndRotation(position, r);
            velocity = Vector3.zero;
            character.RefreshContacts(new ObjectLayer(objectLayer), scene.Engine.NativeSystem);
        }

        public bool CanWalkStairs(Vector3 linearVelocity) => character != null && character.CanWalkStairs(JoltConversionHelpers.ToNumerics(linearVelocity));

        public Vector3 CancelVelocityOnSteepSlopes(Vector3 desired) =>
            character == null ? desired : JoltConversionHelpers.ToUnity(character.CancelVelocityTowardsSteepSlopes(JoltConversionHelpers.ToNumerics(desired)));

        static bool NeutralizeCharacterListener(CharacterVirtual character)
        {
            try
            {
                var api = typeof(Foundation).Assembly.GetType("JoltPhysicsSharp.JoltApi", throwOnError: true);
                var setListener = api.GetMethod("JPH_CharacterVirtual_SetListener", BindingFlags.Public | BindingFlags.Static);
                if (setListener == null)
                {
                    Debug.LogError("[Jolt] Export missing: JPH_CharacterVirtual_SetListener");
                    return false;
                }
                setListener.Invoke(null, new object[] { character.Handle, IntPtr.Zero });
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Jolt] Character listener neutralization failed: " + e.Message);
                return false;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = IsGrounded ? Color.green : Color.blue;
            var c = transform.position + Vector3.up * (halfHeight + radius) * 0.5f;
            Gizmos.DrawWireSphere(c, radius);
            Gizmos.DrawLine(c - Vector3.up * halfHeight, c + Vector3.up * halfHeight);
        }
    }
}