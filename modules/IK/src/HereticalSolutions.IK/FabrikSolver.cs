using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Positional FABRIK solver (Aristidou &amp; Lasenby) with joint
	/// constraint projection and pole support.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per iteration: a backward pass (tip to root) and a forward pass
	/// (root pinned) over world-space positions, an optional
	/// length-preserving pole adjustment, then positions are converted back
	/// to local rotations — projected through each joint's constraint — and
	/// the chain is re-evaluated via forward kinematics.
	/// </para>
	/// <para>
	/// Unreachable targets are handled in O(n): the chain stretches directly
	/// toward the target without iterating.
	/// </para>
	/// <para>
	/// The solver is deterministic for identical inputs, allocates only when
	/// the chain size changes, and is NOT thread-safe.
	/// </para>
	/// </remarks>
	public class FabrikSolver : IIKSolver
	{
		private Vector3[] worldPositions;

		private Quaternion[] worldRotations;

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

			Vector3 rootPosition = worldPositions[0];
			Vector3 target = goal.Position;

			float totalLength = chain.ComputeTotalLength();

			bool reachable =
				Vector3.Distance(rootPosition, target) <= totalLength;

			if (!reachable)
			{
				// Unreachable: lay the chain out along the line to the
				// target, then snap rotations (with constraints) once.
				StretchToward(ref chain, rootPosition, target);

				ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

				LastIterationCount = 1;
				LastError = Vector3.Distance(worldPositions[jointCount], target);

				RotationGoal.Apply(ref chain, goal);

				return LastError <= settings.Tolerance;
			}

			int iteration = 0;

			float error = Vector3.Distance(worldPositions[jointCount], target);

			while (iteration < settings.MaxIterations
				&& error > settings.Tolerance)
			{
				iteration++;

				BackwardPass(ref chain, jointCount, target);

				ForwardPass(ref chain, jointCount, rootPosition);

				if (goal.HasPole)
				{
					ApplyPole(jointCount, goal.PolePosition);
				}

				ApplyPositionsToChain(ref chain, jointCount);

				ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

				error = Vector3.Distance(worldPositions[jointCount], target);
			}

			LastIterationCount = iteration;
			LastError = error;

			RotationGoal.Apply(ref chain, goal);

			return error <= settings.Tolerance;
		}

		/// <summary>
		/// Lays every bone along the straight line from the root toward the
		/// target.
		/// </summary>
		private void StretchToward(
			ref IKChainState chain,
			Vector3 rootPosition,
			Vector3 target)
		{
			int jointCount = chain.JointCount;

			Vector3 direction = NumericsHelpers.SafeNormalize(
				target - rootPosition,
				new Vector3(0f, 0f, 1f));

			worldPositions[0] = rootPosition;

			for (int i = 0; i < jointCount; i++)
			{
				worldPositions[i + 1] =
					worldPositions[i] + direction * chain.Lengths[i];
			}

			ApplyPositionsToChain(ref chain, jointCount);
		}

		/// <summary>
		/// Backward pass: starting from the tip (placed at the target), each
		/// joint is placed at bone-length distance from its child along the
		/// line to it.
		/// </summary>
		private void BackwardPass(ref IKChainState chain, int jointCount, Vector3 target)
		{
			worldPositions[jointCount] = target;

			Vector3 lastValidDirection = new Vector3(0f, 0f, 1f);

			for (int i = jointCount - 1; i >= 0; i--)
			{
				Vector3 direction = NumericsHelpers.SafeNormalize(
					worldPositions[i] - worldPositions[i + 1],
					lastValidDirection);

				lastValidDirection = direction;

				worldPositions[i] =
					worldPositions[i + 1] + direction * chain.Lengths[i];
			}
		}

		/// <summary>
		/// Forward pass: the root is pinned and positions are re-laid toward
		/// the tip, preserving bone lengths.
		/// </summary>
		private void ForwardPass(ref IKChainState chain, int jointCount, Vector3 rootPosition)
		{
			worldPositions[0] = rootPosition;

			Vector3 lastValidDirection = new Vector3(0f, 0f, 1f);

			for (int i = 0; i < jointCount; i++)
			{
				Vector3 direction = NumericsHelpers.SafeNormalize(
					worldPositions[i + 1] - worldPositions[i],
					lastValidDirection);

				lastValidDirection = direction;

				worldPositions[i + 1] =
					worldPositions[i] + direction * chain.Lengths[i];
			}
		}

		/// <summary>
		/// Rotates each interior joint about the line through its neighbours
		/// so it moves toward the pole position. This preserves both
		/// neighbouring bone lengths exactly.
		/// </summary>
		private void ApplyPole(int jointCount, Vector3 polePosition)
		{
			for (int j = 1; j < jointCount; j++)
			{
				Vector3 a = worldPositions[j - 1];
				Vector3 b = worldPositions[j + 1];

				Vector3 axis = b - a;

				if (axis.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
				{
					continue;
				}

				Vector3 axisNormalized = Vector3.Normalize(axis);

				Vector3 toJoint = worldPositions[j] - a;
				Vector3 toPole = polePosition - a;

				Vector3 jointRejection =
					toJoint - axisNormalized * Vector3.Dot(toJoint, axisNormalized);

				Vector3 poleRejection =
					toPole - axisNormalized * Vector3.Dot(toPole, axisNormalized);

				if (jointRejection.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON
					|| poleRejection.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
				{
					continue;
				}

				Quaternion rotation = NumericsHelpers.FromToRotation(
					Vector3.Normalize(jointRejection),
					Vector3.Normalize(poleRejection));

				worldPositions[j] = a + Vector3.Transform(toJoint, rotation);
			}
		}

		/// <summary>
		/// Converts the position layout back into constrained local
		/// rotations, walking from root to tip. Positions are corrected in
		/// place to match the clamped rotations, so state stays consistent
		/// even when constraints bite.
		/// </summary>
		private void ApplyPositionsToChain(ref IKChainState chain, int jointCount)
		{
			Quaternion parentWorld = chain.RootRotation;

			for (int i = 0; i < jointCount; i++)
			{
				Vector3 boneDirection = chain.GetBoneDirection(i);

				Quaternion currentWorld = (parentWorld * chain.LocalRotations[i]);

				Vector3 currentDirection = Vector3.Transform(boneDirection, currentWorld);

				Vector3 desiredDirection = NumericsHelpers.SafeNormalize(
					worldPositions[i + 1] - worldPositions[i],
					currentDirection);

				Quaternion delta = NumericsHelpers.FromToRotation(
					currentDirection,
					desiredDirection);

				Quaternion proposedWorld = (delta * currentWorld);

				Quaternion proposedLocal = (Quaternion.Inverse(parentWorld) * proposedWorld);

				Quaternion clampedLocal = ConstraintProjection.Clamp(
					proposedLocal,
					chain.RestLocalRotations[i],
					chain.Constraints[i],
					boneDirection);

				chain.LocalRotations[i] = clampedLocal;

				Quaternion newWorld = Quaternion.Normalize(
					(parentWorld * clampedLocal));

				// Keep the layout consistent with the clamped chain.
				worldPositions[i + 1] =
					worldPositions[i]
					+ Vector3.Transform(boneDirection, newWorld)
						* chain.Lengths[i];

				parentWorld = newWorld;
			}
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
