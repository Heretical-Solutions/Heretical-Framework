using JoltPhysicsSharp;
using UnityEngine;
using HereticalSolutions.Physics.Jolt;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace HereticalSolutions.Physics.Jolt.Unity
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
        public JoltRigidBodyComponent connectedBody;

        [Tooltip("Anchor position on this body. Interpreted in local space unless anchorsAreWorldSpace is set.")]
        public Vector3 anchor;

        [Tooltip("Anchor position on the connected body.")]
        public Vector3 connectedAnchor;

        public bool anchorsAreWorldSpace;

        public bool startEnabled = true;

        protected Constraint Constraint;
        protected JoltPhysicsScene Scene;
        JoltRigidBodyComponent bodyA;
        JoltRigidBodyComponent bodyB;

        public Constraint Handle => Constraint;
        public bool IsRealized => Constraint != null;

        protected abstract Constraint Build(JoltRigidBodyComponent a, JoltRigidBodyComponent b);

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            ResolveScene();
        }

        void FixedUpdate()
        {
            if (Constraint != null)
            {
                if (NativeBodyOf(bodyA) == null || NativeBodyOf(bodyB) == null)
                    InvalidateBodyReferences();
                return;
            }

            TryRealize();
        }

        void OnDisable()
        {
            RemoveConstraint();
        }

        public virtual void TryRealize()
        {
            if (Constraint != null) return;
            if (connectedBody == null) return;

            if (bodyA == null || NativeBodyOf(bodyA) == null) bodyA = GetComponentInParent<JoltRigidBodyComponent>();
            if (bodyB == null || NativeBodyOf(bodyB) == null) bodyB = connectedBody;

            if (NativeBodyOf(bodyA) == null || NativeBodyOf(bodyB) == null) return;

            ResolveScene();
            var system = NativeSystem();
            if (system == null) return;

            Constraint = Build(bodyA, bodyB);
            if (Constraint == null)
            {
                Debug.LogError("[Jolt] Joint '" + name + "' failed to build a constraint.", this);
                return;
            }

            Constraint.Enabled = startEnabled;
            system.AddConstraint(Constraint);
        }

        public void RemoveConstraint()
        {
            if (Constraint == null) return;
            var system = NativeSystem();
            if (system != null) system.RemoveConstraint(Constraint);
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

        protected static JVector3 V(Vector3 v) => JoltConversionHelpers.ToNumerics(v);
        protected static JQuaternion Q(Quaternion q) => JoltConversionHelpers.ToNumerics(q);

        protected static SpringSettings Spring(float frequency, float damping)
        {
            return new SpringSettings(SpringMode.FrequencyAndDamping, frequency, damping);
        }

        protected static MotorSettings Motor(float frequency, float damping, float forceLimit, float torqueLimit)
        {
            return new MotorSettings(frequency, damping, forceLimit, torqueLimit);
        }

        protected static Body NativeBodyOf(JoltRigidBodyComponent component)
        {
            return component != null && component.RigidBody is JoltRigidBody body ? body.NativeBody : null;
        }

        void ResolveScene()
        {
            if (Scene != null) return;
            Scene = FindObjectOfType<JoltPhysicsScene>();
        }

        PhysicsSystem NativeSystem()
        {
            if (Scene == null || !Scene.IsRunning) return null;
            return Scene.Engine?.NativeSystem;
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