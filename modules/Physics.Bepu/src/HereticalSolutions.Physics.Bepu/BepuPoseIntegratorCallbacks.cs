using System;
using System.Numerics;
using BVec3 = System.Numerics.Vector3;
using BepuPhysics;
using BepuUtilities;

namespace Heretical.Bepu
{
    // Gravity is not a simulation property in Bepu - the application defines velocity integration.
    // This runs over SIMD bundles: each lane of the Wide types is a different body, so per-body
    // data has to be gathered lane by lane.
    public struct BepuPoseIntegratorCallbacks : IPoseIntegratorCallbacks
    {
        public BVec3 Gravity;
        public float LinearDamping;
        public float AngularDamping;
        public CollidableProperty<BepuMaterial> Materials;

        Bodies bodies;
        Vector3Wide gravityWideDt;
        Vector<float> perBodyGravityDt;

        public BepuPoseIntegratorCallbacks(BVec3 gravity, float linearDamping, float angularDamping, CollidableProperty<BepuMaterial> materials) : this()
        {
            Gravity = gravity;
            LinearDamping = linearDamping;
            AngularDamping = angularDamping;
            Materials = materials;
        }

        public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;
        public readonly bool AllowSubstepsForUnconstrainedBodies => false;
        public readonly bool IntegrateVelocityForKinematics => false;

        public void Initialize(Simulation simulation)
        {
            bodies = simulation.Bodies;
        }

        public void PrepareForIntegration(float dt)
        {
            gravityWideDt = Vector3Wide.Broadcast(Gravity * dt);
            perBodyGravityDt = new Vector<float>(dt);
        }

        public void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation, BodyInertiaWide localInertia,
            Vector<int> integrationMask, int workerIndex, Vector<float> dt, ref BodyVelocityWide velocity)
        {
            // Gather per-body gravity scales one lane at a time. Bepu's own benchmark puts this
            // at roughly 50-100 microseconds per frame on a 3970X versus a uniform constant.
            Span<float> scales = stackalloc float[Vector<float>.Count];
            for (int lane = 0; lane < Vector<float>.Count; ++lane)
            {
                var index = bodyIndices[lane];
                if (index >= 0)
                {
                    var handle = bodies.ActiveSet.IndexToHandle[index];
                    scales[lane] = Materials[handle].GravityScale;
                }
            }
            velocity.Linear += gravityWideDt * new Vector<float>(scales);

            if (LinearDamping > 0f)
            {
                var decay = Vector<float>.One / (Vector<float>.One + new Vector<float>(LinearDamping) * dt);
                velocity.Linear *= decay;
            }
            if (AngularDamping > 0f)
            {
                var decay = Vector<float>.One / (Vector<float>.One + new Vector<float>(AngularDamping) * dt);
                velocity.Angular *= decay;
            }
        }
    }
}