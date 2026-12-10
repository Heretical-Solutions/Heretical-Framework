using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Cyclic Coordinate Descent solver: sweeps the chain from tip to root,
	/// rotating each joint by the shortest arc taking the end effector toward
	/// the target, projected through the joint's constraint.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Cheap and robust, well suited to long chains and unreachable targets
	/// (it saturates toward the target instead of oscillating).
	/// </para>
	/// <para>
	/// The solver is deterministic for identical inputs, allocates only when
	/// the chain size changes, and is NOT thread-safe.
	/// </para>
	/// </remarks>
	public class CcdSolver : IIKSolver
	{
		private Vector3[] worldPositions;

		private Quaternion[] worldRotations;

		private float[] jointWeights;

		private float maxStepDegrees = 30f;

		/// <summary>
		/// Maximum rotation applied to a single joint per sweep, in degrees.
		/// Limits overshoot on stiff chains. Must be positive.
		/// </summary>
		public float MaxStepDegrees
		{
			get => maxStepDegrees;
			set => maxStepDegrees = MathF.Max(0.01f, value);
		}

		/// <summary>
		/// Optional per-joint weights in [0, 1] scaling each joint's rotation
		/// per sweep (index 0 = root). Null or shorter arrays default to 1.
		/// Use lower weights near the root for limb-like posture.
		/// </summary>
		public float[] JointWeights
		{
			get => jointWeights;
			set => jointWeights = value;
		}

		/// <inheritdoc/>
		public int LastIterationCount { get; private set; }

		/// <inheritdoc/>
		public float LastError { get; private set; }

		/// <inheritdoc/>
		public bool Solve(
			ref IKChainState chain,
			in IKGoal goal,
			in IKSolveSettings settings)
		{
			if (!chain.IsValid)
			{
				throw new InvalidOperationException(
					"IKChainState is invalid (missing or mismatched arrays)");
			}

			int jointCount = chain.JointCount;

			if (jointCount == 0)
			{
				LastIterationCount = 0;
				LastError = Vector3.Distance(chain.RootPosition, goal.Position);

				return LastError <= settings.Tolerance;
			}

			EnsureCapacity(jointCount);

			ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

			Vector3 target = goal.Position;

			float error = Vector3.Distance(worldPositions[jointCount], target);

			int iteration = 0;

			while (iteration < settings.MaxIterations
				&& error > settings.Tolerance)
			{
				iteration++;

				for (int i = jointCount - 1; i >= 0; i--)
				{
					// Re-evaluate so this joint sees the changes made to the
					// joints further out during this sweep.
					ForwardKinematics.Evaluate(
						chain,
						worldPositions,
						worldRotations);

					Vector3 toEndEffector =
						worldPositions[jointCount] - worldPositions[i];

					Vector3 toTarget = target - worldPositions[i];

					if (toEndEffector.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON
						|| toTarget.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
					{
						continue;
					}

					Quaternion delta = NumericsHelpers.FromToRotation(
						Vector3.Normalize(toEndEffector),
						Vector3.Normalize(toTarget));

					delta = ScaleRotation(delta, GetWeight(i), maxStepDegrees);

					Quaternion parentWorld = i == 0
						? chain.RootRotation
						: worldRotations[i - 1];

					Quaternion proposedWorld = (delta * worldRotations[i]);

					Quaternion proposedLocal = (Quaternion.Inverse(parentWorld) * proposedWorld);

					chain.LocalRotations[i] = ConstraintProjection.Clamp(
						proposedLocal,
						chain.RestLocalRotations[i],
						chain.Constraints[i],
						chain.GetBoneDirection(i));
				}

				ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

				error = Vector3.Distance(worldPositions[jointCount], target);
			}

			LastIterationCount = iteration;
			LastError = error;

			RotationGoal.Apply(ref chain, goal);

			return error <= settings.Tolerance;
		}

		/// <summary>
		/// Scales a rotation by a weight and clamps its angle, in degrees.
		/// </summary>
		private static Quaternion ScaleRotation(
			Quaternion rotation,
			float weight,
			float maxStepDegrees)
		{
			NumericsHelpers.ToAxisAngle(rotation, out Vector3 axis, out float angle);

			angle = MathF.Min(
				angle * NumericsHelpers.Saturate(weight),
				NumericsHelpers.DegToRad(maxStepDegrees));

			if (angle < NumericsHelpers.EPSILON)
			{
				return Quaternion.Identity;
			}

			return Quaternion.CreateFromAxisAngle(axis, angle);
		}

		private float GetWeight(int jointIndex)
		{
			if (jointWeights == null
				|| jointIndex >= jointWeights.Length)
			{
				return 1f;
			}

			return jointWeights[jointIndex];
		}

		private void EnsureCapacity(int jointCount)
		{
			if (worldPositions == null
				|| worldPositions.Length != jointCount + 1)
			{
				worldPositions = new Vector3[jointCount + 1];
			}

			if (worldRotations == null
				|| worldRotations.Length != jointCount)
			{
				worldRotations = new Quaternion[jointCount];
			}
		}
	}
}
