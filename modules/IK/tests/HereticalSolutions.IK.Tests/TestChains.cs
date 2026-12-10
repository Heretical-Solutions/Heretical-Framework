using NUnit.Framework;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	/// <summary>
	/// Shared chain builders for solver tests.
	/// </summary>
	internal static class TestChains
	{
		public static IKChainState CreateChain(
			int jointCount,
			float boneLength = 1f,
			IKJointConstraint? constraint = null)
		{
			var state = new IKChainState
			{
				RootPosition = Vector3.Zero,
				RootRotation = Quaternion.Identity,
				RestLocalRotations = new Quaternion[jointCount],
				LocalRotations = new Quaternion[jointCount],
				Lengths = new float[jointCount],
				Constraints = new IKJointConstraint[jointCount]
			};

			for (int i = 0; i < jointCount; i++)
			{
				state.RestLocalRotations[i] = Quaternion.Identity;
				state.LocalRotations[i] = Quaternion.Identity;
				state.Lengths[i] = boneLength;
				state.Constraints[i] = constraint ?? IKJointConstraint.Free;
			}

			return state;
		}

		public static IKChainState Clone(in IKChainState source)
		{
			return new IKChainState
			{
				RootPosition = source.RootPosition,
				RootRotation = source.RootRotation,
				RestLocalRotations = (Quaternion[])source.RestLocalRotations.Clone(),
				LocalRotations = (Quaternion[])source.LocalRotations.Clone(),
				Lengths = (float[])source.Lengths.Clone(),
				Constraints = (IKJointConstraint[])source.Constraints.Clone()
			};
		}

		public static Vector3[] EvaluatePositions(in IKChainState chain)
		{
			var positions = new Vector3[chain.JointCount + 1];
			var rotations = new Quaternion[chain.JointCount];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			return positions;
		}

		public static Quaternion[] EvaluateRotations(in IKChainState chain)
		{
			var positions = new Vector3[chain.JointCount + 1];
			var rotations = new Quaternion[chain.JointCount];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			return rotations;
		}
	}
}
