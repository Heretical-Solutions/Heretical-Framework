using System;
using BepuPhysics;
using BepuPhysics.Constraints;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    [DefaultExecutionOrder(-50)]
    public abstract class BepuJoint : MonoBehaviour
    {
        public BepuBody connectedBody;

        [Tooltip("Anchor on this body, in local space (or world space if anchorsAreWorldSpace).")]
        public UVector3 anchor;

        [Tooltip("Anchor on the connected body, in local space (or world space if anchorsAreWorldSpace).")]
        public UVector3 connectedAnchor;

        public bool anchorsAreWorldSpace;

        public bool startEnabled = true;
        public float springFrequency = 30f;
        public float springDampingRatio = 1f;

        protected ConstraintHandle Handle;
        protected bool Realized;
        protected BepuWorld World;
        BepuBody bodyA;
        BepuBody bodyB;

        public bool IsRealized => Realized;
        public ConstraintHandle? ConstraintHandle => Realized ? Handle : (ConstraintHandle?)null;

        protected SpringSettings Spring => new SpringSettings(springFrequency, springDampingRatio);
        protected MotorSettings Motor(float maximumForce, float softness) => new MotorSettings(maximumForce, softness);

        // Bepu constraints take offsets and axes in each body's LOCAL space, relative to that
        // body's center of mass - the opposite of Jolt, which accepts world-space anchors. So the
        // default path (anchorsAreWorldSpace == false) must pass authored values through
        // untouched; only the world-space path converts. Converting on the default path hands
        // Bepu a world position as if it were a local offset, producing enormous constraint
        // targets that detonate the scene.
        protected UVector3 OffsetA(UVector3 authored)
        {
            if (!anchorsAreWorldSpace) return authored;
            return authored - CenterOfMass(bodyA);
        }

        protected UVector3 OffsetB(UVector3 authored)
        {
            if (!anchorsAreWorldSpace) return authored;
            return authored - CenterOfMass(connectedBody);
        }

        protected UVector3 AxisA(UVector3 authored)
        {
            if (!anchorsAreWorldSpace) return authored.normalized;
            return Quaternion.Inverse(transform.rotation) * authored.normalized;
        }

        protected UVector3 AxisB(UVector3 authored)
        {
            if (!anchorsAreWorldSpace) return authored.normalized;
            return Quaternion.Inverse(connectedBody.transform.rotation) * authored.normalized;
        }

        protected UVector3 CenterOfMass(BepuBody body)
        {
            if (body == null) return UVector3.zero;
            if (!body.IsStatic && body.BodyHandle.HasValue && World != null && BepuWorld.IsInitialized)
                return World.Bodies[body.BodyHandle.Value].Pose.Position.ToUnity();
            return body.transform.position;
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            World = BepuWorld.Ensure();
            if (World != null) World.RegisterJoint(this);
        }

        public void TryRealize()
        {
            if (Realized) return;
            if (World == null || !BepuWorld.IsInitialized) return;
            if (connectedBody == null) return;

            if (bodyA == null || !bodyA.HasBepuBody) bodyA = GetComponentInParent<BepuBody>();
            if (bodyB == null || !bodyB.HasBepuBody) bodyB = connectedBody;
            if (bodyA == null || !bodyA.HasBepuBody || bodyB == null || !bodyB.HasBepuBody) return;

            if (WarnIfStaticAnchor()) return;
            if (!Add()) return;
            Realized = true;
            OnRealized();
        }

        // Implemented per constraint type; returns false when the operand shapes cannot support it.
        protected abstract bool Add();

        // Hook for types that attach a secondary motor constraint once the main one exists.
        protected virtual void OnRealized() { }

        public void RemoveConstraint()
        {
            if (!Realized) return;
            Realized = false;
            if (BepuWorld.ShouldSkipPerObjectTeardown) return;
            if (World == null || !BepuWorld.IsInitialized) return;
            // Bepu frees a body's constraints when the body is removed, and Unity tears components
            // down in an order I do not control. Removing an already-freed handle trips Bepu's
            // internal assertion and throws, so existence is checked first.
            if (World.Solver.ConstraintExists(Handle)) World.Solver.Remove(Handle);
        }

        public void InvalidateBodyReferences()
        {
            RemoveConstraint();
            bodyA = null;
            bodyB = null;
        }

        // Bepu constraints operate on bodies only: StaticHandle is not an accepted operand, so an
        // anchor meant to be immovable must be Kinematic (infinite mass, driven by its transform)
        // rather than Static. AddCollider-style static geometry still collides; it just cannot be
        // welded, hinged, or sprung.
        protected bool TwoBodiesAvailable
        {
            get
            {
                if (bodyA == null || !bodyA.BodyHandle.HasValue || bodyB == null || !bodyB.BodyHandle.HasValue)
                    return false;
                return true;
            }
        }

        protected bool WarnIfStaticAnchor()
        {
            if (connectedBody != null && connectedBody.IsStatic)
            {
                Debug.LogWarning("[Bepu] '" + name + "' cannot constrain against the static body '" +
                    connectedBody.name + "'; Bepu constraints only accept dynamic or kinematic operands. " +
                    "Set that body's motionType to Kinematic.", this);
                return true;
            }
            return false;
        }

        protected BepuBody BodyA => bodyA;
        protected BepuBody BodyB => bodyB;

        protected virtual void OnDisable()
        {
            if (World != null) World.UnregisterJoint(this);
            RemoveConstraint();
        }

        void OnDrawGizmosSelected()
        {
            if (connectedBody == null) return;
            var a = anchorsAreWorldSpace ? anchor : transform.TransformPoint(anchor);
            var b = anchorsAreWorldSpace ? connectedAnchor : connectedBody.transform.TransformPoint(connectedAnchor);
            Gizmos.color = Realized ? Color.green : Color.red;
            Gizmos.DrawWireSphere(a, 0.08f);
            Gizmos.DrawWireSphere(b, 0.08f);
            Gizmos.DrawLine(a, b);
        }
    }
}
