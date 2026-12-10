using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Applies an end-effector rotation goal to a solved chain.
	/// </summary>
	/// <remarks>
	/// The rotation goal is a separate objective applied after positional
	/// convergence: the last joint's local rotation is blended toward the
	/// goal rotation and clamped by its constraint. A high
	/// <see cref="IKGoal.RotationWeight"/> may trade off end-effector
	/// position accuracy, since rotating the last bone moves the end
	/// effector when the last bone has non-zero length.
	/// </remarks>
	public static class RotationGoal
	{
		/// <summary>
		/// Blends the last joint's rotation toward the goal rotation.
		/// No-op when the goal has no rotation target, the weight is zero,
		/// or the chain is empty.
		/// </summary>
		/// <param name="chain">The chain state to modify.</param>
		/// <param name="goal">The goal carrying the rotation target.</param>
		public static void Apply(ref IKChainState chain, in IKGoal goal)
		{
			int jointCount = chain.JointCount;

			if (jointCount == 0
				|| !goal.HasRotationGoal
				|| goal.RotationWeight <= 0f)
			{
				return;
			}

			int last = jointCount - 1;

			// World rotation of the last joint's parent.
			Quaternion parentWorld = chain.RootRotation;

			for (int i = 0; i < last; i++)
			{
				parentWorld = Quaternion.Normalize(
					(parentWorld * chain.LocalRotations[i]));
			}

			Quaternion targetLocal = (Quaternion.Inverse(parentWorld) * goal.Rotation);

			Quaternion blended = Quaternion.Slerp(
				chain.LocalRotations[last],
				targetLocal,
				NumericsHelpers.Saturate(goal.RotationWeight));

			chain.LocalRotations[last] = ConstraintProjection.Clamp(
				blended,
				chain.RestLocalRotations[last],
				chain.Constraints[last],
				chain.GetBoneDirection(last));
		}
	}
}
