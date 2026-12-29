using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    public enum JoltDoFMode
    {
        Free,
        Fixed,
        Limited,
    }

    [DefaultExecutionOrder(-50)]
    public abstract class JoltJoint : MonoBehaviour
    {
        public JoltBody connectedBody;

        [Tooltip("Anchor position on this body. Interpreted in local space unless anchorsAreWorldSpace is set.")]
        public Vector3 anchor;

        [Tooltip("Anchor position on the connected body.")]
        public Vector3 connectedAnchor;

        public bool anchorsAreWorldSpace;

        public bool startEnabled = true;

        protected Constraint Constraint;
        protected JoltWorld World;
        JoltBody bodyA;
        JoltBody bodyB;

        public Constraint Handle => Constraint;
        public bool IsRealized => Constraint != null;

        protected abstract Constraint Build(JoltBody a, JoltBody b);

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            World = JoltWorld.Ensure();
            if (World != null) World.RegisterJoint(this);
        }

        public virtual void TryRealize()
        {
            if (Constraint != null) return;
            if (connectedBody == null) return;

            if (bodyA == null || !bodyA.HasJoltBody) bodyA = GetComponentInParent<JoltBody>();
            if (bodyB == null || !bodyB.HasJoltBody) bodyB = connectedBody;

            if (bodyA == null || !bodyA.HasJoltBody || bodyB == null || !bodyB.HasJoltBody) return;

            World = JoltWorld.Instance;
            if (World == null || !JoltWorld.IsInitialized) return;

            Constraint = Build(bodyA, bodyB);
            if (Constraint == null)
            {
                Debug.LogError("[Jolt] Joint '" + name + "' failed to build a constraint.", this);
                return;
            }

            Constraint.Enabled = startEnabled;
            World.System.AddConstraint(Constraint);
        }

        public void RemoveConstraint()
        {
            if (Constraint == null) return;
            if (World != null && JoltWorld.IsInitialized) World.System.RemoveConstraint(Constraint);
            Constraint.Dispose();
            Constraint = null;
        }

        public void InvalidateBodyReferences()
        {
            RemoveConstraint();
            bodyA = null;
            bodyB = null;
        }

        protected Vector3 WorldA(Vector3 local) => anchorsAreWorldSpace ? local : transform.TransformPoint(local);
        protected Vector3 WorldB(Vector3 local) => anchorsAreWorldSpace ? local : connectedBody.transform.TransformPoint(local);
        protected Vector3 DirA(Vector3 local) => anchorsAreWorldSpace ? local.normalized : transform.TransformDirection(local).normalized;
        protected Vector3 DirB(Vector3 local) => anchorsAreWorldSpace ? local.normalized : connectedBody.transform.TransformDirection(local).normalized;

        protected static JVector3 V(Vector3 v) => v.ToJolt();
        protected static JQuaternion Q(Quaternion q) => q.ToJolt();

        protected static SpringSettings Spring(float frequency, float damping)
        {
            return new SpringSettings(SpringMode.FrequencyAndDamping, frequency, damping);
        }

        protected static MotorSettings Motor(float frequency, float damping, float forceLimit, float torqueLimit)
        {
            return new MotorSettings(frequency, damping, forceLimit, torqueLimit);
        }

        void OnDisable()
        {
            if (World != null) World.UnregisterJoint(this);
            RemoveConstraint();
        }

        void OnDrawGizmosSelected()
        {
            if (connectedBody == null) return;
            var a = anchorsAreWorldSpace ? anchor : transform.TransformPoint(anchor);
            var b = anchorsAreWorldSpace ? connectedAnchor : connectedBody.transform.TransformPoint(connectedAnchor);
            Gizmos.color = Constraint != null ? Color.green : Color.red;
            Gizmos.DrawWireSphere(a, 0.08f);
            Gizmos.DrawWireSphere(b, 0.08f);
            Gizmos.DrawLine(a, b);
        }
    }
}
