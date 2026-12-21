using UnityEngine;

using HereticalSolutions.Math;
using HereticalSolutions.Math.Unity;

using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// Solver algorithm used by a 2D chain.
	/// </summary>
	public enum EIKSolver2D
	{
		Fabrik,
		Ccd,
		GradientDescent,
		DampedLeastSquares
	}

	/// <summary>
	/// Convenience solver for 2D chains: projects the target onto the XY
	/// plane through the chain root and forces every joint to a hinge about
	/// the plane normal, keeping the whole chain planar.
	/// </summary>
	/// <remarks>
	/// The hinge axis is computed per joint as the world +Z direction
	/// expressed in the joint's constraint frame (the frame where the bone
	/// points along +Z), so in-plane bending works regardless of which
	/// local direction each bone points along at bind time.
	/// </remarks>
	[AddComponentMenu("Heretical/IK/2D Chain Solver")]
	public class IKChain2DComponent : AIKSolverComponent
	{
		[Header("2D settings")]

		[SerializeField]
		private EIKSolver2D solverType = EIKSolver2D.Fabrik;

		[SerializeField]
		private float minAngle = -180f;

		[SerializeField]
		private float maxAngle = 180f;

		[Header("CCD")]

		[SerializeField]
		private float ccdMaxStepDegrees = 30f;

		[Header("Gradient descent")]

		[SerializeField]
		private float gdLearningRate = 1f;

		[SerializeField]
		private float gdMomentum = 0.5f;

		[Header("Damped least squares")]

		[SerializeField]
		private float dlsDamping = 1e-2f;

		/// <summary>
		/// 2D chains solve purely in the plane: rest rotations are identity
		/// so per-segment rest rotations (visual noise on a planar rig) do
		/// not skew the solve. This mirrors the legacy 2D module, which
		/// solved purely from 2D world positions.
		/// </summary>
		protected override Quaternion ResolveRestRotation(int index)
		{
			return Quaternion.Identity;
		}

		protected override IIKSolver CreateSolver()
		{
			// Solve in the plane only: the target's off-plane component is
			// discarded before reaching the solver, and the hinge
			// constraints below keep the posture in-plane.
			projectTargetToPlane = true;

			targetPlaneNormal = UnityEngine.Vector3.forward;

			int jointCount = chain.JointCount;

			// At build time LocalRotations == RestLocalRotations, so FK
			// yields the rest world rotations.
			var positions = new Vector3[jointCount + 1];
			var restWorldRotations = new Quaternion[jointCount];

			ForwardKinematics.Evaluate(chain, positions, restWorldRotations);

			var worldPlaneNormal = new Vector3(0f, 0f, 1f);

			for (int i = 0; i < jointCount; i++)
			{
				// Plane normal in the joint's rest local frame.
				Vector3 normalRestLocal = Vector3.Transform(worldPlaneNormal, Quaternion.Inverse(restWorldRotations[i]));

				// ... and in the constraint frame (bone along +Z).
				Quaternion frame = ConstraintProjection.GetFrameRotation(
					chain.GetBoneDirection(i));

				Vector3 hingeAxis = NumericsHelpers.SafeNormalize(
					Vector3.Transform(normalRestLocal, Quaternion.Inverse(frame)),
					new Vector3(1f, 0f, 0f));

				chain.Constraints[i] = IKJointConstraint.Hinge(
					hingeAxis,
					minAngle,
					maxAngle);
			}

			switch (solverType)
			{
				case EIKSolver2D.Ccd:

					return new CcdSolver
					{
						MaxStepDegrees = ccdMaxStepDegrees
					};

				case EIKSolver2D.GradientDescent:

					return new GradientDescentSolver
					{
						LearningRate = gdLearningRate,
						MomentumFactor = gdMomentum
					};

				case EIKSolver2D.DampedLeastSquares:

					return new DampedLeastSquaresSolver
					{
						Damping = dlsDamping
					};

				case EIKSolver2D.Fabrik:
				default:

					return new FabrikSolver();
			}
		}
	}
}
