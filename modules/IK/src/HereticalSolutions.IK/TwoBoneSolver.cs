using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Analytic two-bone IK solver with optional pole control.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Requires a chain of exactly two joints. The interior-joint angle comes
	/// from the law of cosines; the bend plane is defined by the pole hint
	/// when present, otherwise by the chain's current pose. Fully unreachable
	/// targets are handled in constant time by laying both bones straight
	/// toward the target. The end-effector rotation goal, when set, is applied
	/// after the positional solve via <see cref="RotationGoal"/>.
	/// </para>
	/// <para>
	/// Every joint is aimed in world space and then projected through its
	/// constraint with <see cref="ConstraintProjection.Clamp(in Quaternion, in Quaternion, in IKJointConstraint, in Vector3)"/>, honoring
	/// per-joint bone directions (<see cref="IKChainState.BoneDirectionsLocal"/>).
	/// </para>
	/// <para>
	/// Deterministic for identical inputs, allocation-free once the internal
	/// buffers are sized (only on the first solve of a given chain size), and
	/// NOT thread-safe. The bone axis convention is local +Z unless the chain
	/// supplies <see cref="IKChainState.BoneDirectionsLocal"/>.
	/// </para>
	/// <para>
	/// Invalid-chain contract, mirroring the other solvers: a malformed
	/// <see cref="IKChainState"/> (missing or mismatched arrays) throws
	/// <see cref="InvalidOperationException"/>; a well-formed chain whose
	/// joint count is not exactly 2 is left unmodified and returns false.
	/// </para>
	/// </remarks>
	public class TwoBoneSolver : IIKSolver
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

			if (chain.JointCount != 2)
			{
				// Documented contract: exactly two joints are required. The
				// chain is reported as unsolved without being modified; the
				// error is measured from the root, matching the empty-chain
				// convention of the other solvers.
				LastIterationCount = 0;
				LastError = Vector3.Distance(chain.RootPosition, goal.Position);

				return false;
			}

			EnsureCapacity();

			ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

			Vector3 root = worldPositions[0];
			Vector3 currentMid = worldPositions[1];
			Vector3 target = goal.Position;

			float initialError = Vector3.Distance(worldPositions[2], target);

			if (initialError <= settings.Tolerance)
			{
				// Already at the target: no positional work needed.
				LastIterationCount = 0;
				LastError = initialError;

				RotationGoal.Apply(ref chain, goal);

				return true;
			}

			Vector3 toTarget = target - root;

			float distance = toTarget.Length();

			float a = chain.Lengths[0];
			float b = chain.Lengths[1];

			float maxReach = a + b;
			float minReach = MathF.Abs(a - b);

			// Direction to the (possibly clamped) end position.
			Vector3 u = NumericsHelpers.SafeNormalize(
				toTarget,
				NumericsHelpers.SafeNormalize(
					currentMid - root,
					new Vector3(0f, 0f, 1f)));

			float d = NumericsHelpers.Clamp(distance, minReach, maxReach);

			// Bend-plane reference, perpendicular to the root-to-target axis.
			// Priority: pole hint, then current mid-joint direction, then any
			// stable perpendicular.
			Vector3 reference = goal.HasPole
				? goal.PolePosition - root
				: currentMid - root;

			Vector3 bend = reference - u * Vector3.Dot(reference, u);

			if (bend.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
			{
				Vector3 midDirection = currentMid - root;

				bend = midDirection - u * Vector3.Dot(midDirection, u);
			}

			if (bend.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
			{
				bend = AnyPerpendicular(u);
			}

			bend = Vector3.Normalize(bend);

			Vector3 desiredMid;
			Vector3 desiredEnd;

			if (a <= NumericsHelpers.EPSILON || b <= NumericsHelpers.EPSILON)
			{
				// A zero-length bone leaves no triangle to solve; degrade to
				// straight-line placement without producing NaN.
				desiredMid = root + u * MathF.Min(distance, a);
				desiredEnd = root + u * d;
			}
			else
			{
				float cosAlpha;

				if (d <= NumericsHelpers.EPSILON)
				{
					// Target at the root: fold the chain as far as it allows.
					cosAlpha = -1f;
				}
				else
				{
					// Law of cosines at the root joint.
					cosAlpha = (a * a + d * d - b * b) / (2f * a * d);
				}

				float alpha = MathF.Acos(
					NumericsHelpers.Clamp(cosAlpha, -1f, 1f));

				Vector3 bone0Direction =
					u * MathF.Cos(alpha) + bend * MathF.Sin(alpha);

				desiredMid = root + bone0Direction * a;

				// The second bone spans from the mid joint to the clamped end
				// position; the law of cosines guarantees its length is b.
				desiredEnd = root + u * d;
			}

			Quaternion parentWorld = chain.RootRotation;

			parentWorld = AimJoint(
				ref chain,
				0,
				parentWorld,
				NumericsHelpers.SafeNormalize(desiredMid - root, u));

			AimJoint(
				ref chain,
				1,
				parentWorld,
				NumericsHelpers.SafeNormalize(desiredEnd - desiredMid, u));

			ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

			LastError = Vector3.Distance(worldPositions[2], target);
			LastIterationCount =
				goal.HasRotationGoal && goal.RotationWeight > 0f ? 2 : 1;

			RotationGoal.Apply(ref chain, goal);

			return LastError <= settings.Tolerance;
		}

		/// <summary>
		/// Aims a joint's world bone direction at <paramref name="desiredDirection"/>
		/// (normalized), preserving its current twist, and projects the result
		/// through the joint's constraint.
		/// </summary>
		/// <returns>The joint's new normalized world rotation.</returns>
		private static Quaternion AimJoint(
			ref IKChainState chain,
			int index,
			Quaternion parentWorld,
			Vector3 desiredDirection)
		{
			Vector3 boneDirection = chain.GetBoneDirection(index);

			Quaternion currentWorld = Quaternion.Normalize(
				(parentWorld * chain.LocalRotations[index]));

			Vector3 currentDirection = NumericsHelpers.SafeNormalize(
				Vector3.Transform(boneDirection, currentWorld),
				Vector3.Transform(new Vector3(0f, 0f, 1f), currentWorld));

			Quaternion delta = NumericsHelpers.FromToRotation(
				currentDirection,
				desiredDirection);

			Quaternion proposedWorld = (delta * currentWorld);

			Quaternion proposedLocal =
				(Quaternion.Inverse(parentWorld) * proposedWorld);

			Quaternion clampedLocal = ConstraintProjection.Clamp(
				proposedLocal,
				chain.RestLocalRotations[index],
				chain.Constraints[index],
				boneDirection);

			chain.LocalRotations[index] = clampedLocal;

			return Quaternion.Normalize(parentWorld * clampedLocal);
		}

		/// <summary>
		/// Any unit vector perpendicular to <paramref name="unitAxis"/>. Used
		/// only when the bend plane is otherwise degenerate.
		/// </summary>
		private static Vector3 AnyPerpendicular(Vector3 unitAxis)
		{
			Vector3 reference =
				MathF.Abs(unitAxis.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;

			return Vector3.Normalize(Vector3.Cross(unitAxis, reference));
		}

		private void EnsureCapacity()
		{
			if (worldPositions == null || worldPositions.Length != 3)
			{
				worldPositions = new Vector3[3];
			}

			if (worldRotations == null || worldRotations.Length != 2)
			{
				worldRotations = new Quaternion[2];
			}
		}
	}
}
