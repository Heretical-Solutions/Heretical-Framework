using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Forward kinematics evaluation for IK chains.
	/// </summary>
	/// <remarks>
	/// This is the ONLY place world geometry is derived from chain state.
	/// Solvers and components must use these methods instead of maintaining
	/// positional state themselves.
	/// </remarks>
	public static class ForwardKinematics
	{
		/// <summary>
		/// The bone axis in joint-local space. All bones point along local +Z.
		/// </summary>
		public static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		/// <summary>
		/// Evaluates world-space joint positions and rotations for the whole
		/// chain.
		/// </summary>
		/// <param name="chain">The chain state to evaluate.</param>
		/// <param name="worldPositions">
		/// Output buffer of world positions. Length must be
		/// <see cref="IKChainState.JointCount"/> + 1. Index 0 is the root,
		/// index <c>JointCount</c> is the end effector.
		/// </param>
		/// <param name="worldRotations">
		/// Output buffer of world rotations. Length must be
		/// <see cref="IKChainState.JointCount"/>.
		/// </param>
		/// <exception cref="InvalidOperationException">
		/// The chain state is invalid (missing or mismatched arrays).
		/// </exception>
		/// <exception cref="ArgumentException">
		/// An output buffer has the wrong size.
		/// </exception>
		public static void Evaluate(
			in IKChainState chain,
			Vector3[] worldPositions,
			Quaternion[] worldRotations)
		{
			Validate(chain, worldPositions, worldRotations);

			int jointCount = chain.JointCount;

			worldPositions[0] = chain.RootPosition;

			Quaternion worldRotation = chain.RootRotation;

			Vector3 position = chain.RootPosition;

			for (int i = 0; i < jointCount; i++)
			{
				// Normalized to prevent drift over long chains.
				worldRotation = Quaternion.Normalize(
					(worldRotation * chain.LocalRotations[i]));

				worldRotations[i] = worldRotation;

				position += Vector3.Transform(chain.GetBoneDirection(i), worldRotation)
					* chain.Lengths[i];

				worldPositions[i + 1] = position;
			}
		}

		/// <summary>
		/// Computes the world-space end-effector position without requiring
		/// output buffers.
		/// </summary>
		/// <param name="chain">The chain state to evaluate.</param>
		/// <returns>
		/// The end-effector world position. For an empty chain this is the
		/// root position.
		/// </returns>
		public static Vector3 GetEndEffectorPosition(in IKChainState chain)
		{
			if (!chain.IsValid)
			{
				throw new InvalidOperationException(
					"IKChainState is invalid (missing or mismatched arrays)");
			}

			int jointCount = chain.JointCount;

			Quaternion worldRotation = chain.RootRotation;

			Vector3 position = chain.RootPosition;

			for (int i = 0; i < jointCount; i++)
			{
				worldRotation = Quaternion.Normalize(
					(worldRotation * chain.LocalRotations[i]));

				position += Vector3.Transform(chain.GetBoneDirection(i), worldRotation)
					* chain.Lengths[i];
			}

			return position;
		}

		/// <summary>
		/// Computes the distance between the end effector and a target
		/// position.
		/// </summary>
		public static float ComputeEndEffectorError(
			in IKChainState chain,
			Vector3 targetPosition)
		{
			return Vector3.Distance(
				GetEndEffectorPosition(chain),
				targetPosition);
		}

		private static void Validate(
			in IKChainState chain,
			Vector3[] worldPositions,
			Quaternion[] worldRotations)
		{
			if (!chain.IsValid)
			{
				throw new InvalidOperationException(
					"IKChainState is invalid (missing or mismatched arrays)");
			}

			int jointCount = chain.JointCount;

			if (worldPositions == null
				|| worldPositions.Length != jointCount + 1)
			{
				throw new ArgumentException(
					$"worldPositions must have length {jointCount + 1} " +
					$"(JointCount + 1)",
					nameof(worldPositions));
			}

			if (worldRotations == null
				|| worldRotations.Length != jointCount)
			{
				throw new ArgumentException(
					$"worldRotations must have length {jointCount} " +
					$"(JointCount)",
					nameof(worldRotations));
			}
		}
	}
}
