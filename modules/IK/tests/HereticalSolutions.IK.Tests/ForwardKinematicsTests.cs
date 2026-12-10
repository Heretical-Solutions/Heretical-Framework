using NUnit.Framework;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class ForwardKinematicsTests
	{
		private const float EPSILON = 1e-3f;

		private static IKChainState CreateChain(
			int jointCount,
			float boneLength = 1f)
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
			}

			return state;
		}

		private static void AssertPosition(
			Vector3 actual,
			Vector3 expected,
			string message = null)
		{
			Assert.Less(
				Vector3.Distance(actual, expected),
				EPSILON,
				$"{message} — expected {expected}, got {actual}");
		}

		[Test]
		public void StraightChain_IdentityRotations_BonesAlongForwardZ()
		{
			var chain = CreateChain(3);

			var positions = new Vector3[4];
			var rotations = new Quaternion[3];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[0], new Vector3(0f, 0f, 0f), "root");
			AssertPosition(positions[1], new Vector3(0f, 0f, 1f), "joint 1");
			AssertPosition(positions[2], new Vector3(0f, 0f, 2f), "joint 2");
			AssertPosition(positions[3], new Vector3(0f, 0f, 3f), "end effector");
		}

		[Test]
		public void NinetyDegreeYaw_FirstJoint_BendsChainAlongX()
		{
			var chain = CreateChain(3);

			// Unity convention: +90 degrees about +Y maps +Z to +X.
			chain.LocalRotations[0] = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(90f));

			var positions = new Vector3[4];
			var rotations = new Quaternion[3];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[1], new Vector3(1f, 0f, 0f), "joint 1");
			AssertPosition(positions[2], new Vector3(2f, 0f, 0f), "joint 2");
			AssertPosition(positions[3], new Vector3(3f, 0f, 0f), "end effector");
		}

		[Test]
		public void NinetyDegreePitch_FirstJoint_BendsChainAlongMinusY()
		{
			var chain = CreateChain(2);

			// Unity convention: +90 degrees about +X maps +Z to -Y.
			chain.LocalRotations[0] = Quaternion.CreateFromAxisAngle(
				new Vector3(1f, 0f, 0f),
				NumericsHelpers.DegToRad(90f));

			var positions = new Vector3[3];
			var rotations = new Quaternion[2];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[1], new Vector3(0f, -1f, 0f), "joint 1");
			AssertPosition(positions[2], new Vector3(0f, -2f, 0f), "end effector");
		}

		[Test]
		public void ChainedRotations_ComposeThroughJoints()
		{
			var chain = CreateChain(3);

			Quaternion yaw90 = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(90f));

			chain.LocalRotations[0] = yaw90;
			chain.LocalRotations[1] = yaw90;

			// Joint 1 world rotation = Ry(180) => its bone points along -Z.
			var positions = new Vector3[4];
			var rotations = new Quaternion[3];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[1], new Vector3(1f, 0f, 0f), "joint 1");
			AssertPosition(positions[2], new Vector3(1f, 0f, -1f), "joint 2");
			AssertPosition(positions[3], new Vector3(1f, 0f, -2f), "end effector");
		}

		[Test]
		public void RootTransform_IsRespected()
		{
			var chain = CreateChain(2);

			chain.RootPosition = new Vector3(1f, 2f, 3f);
			chain.RootRotation = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(90f));

			var positions = new Vector3[3];
			var rotations = new Quaternion[2];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[0], new Vector3(1f, 2f, 3f), "root");
			AssertPosition(positions[1], new Vector3(2f, 2f, 3f), "joint 1");
			AssertPosition(positions[2], new Vector3(3f, 2f, 3f), "end effector");
		}

		[Test]
		public void BoneLengths_ScaleSegments()
		{
			var chain = CreateChain(2);

			chain.Lengths[0] = 0.5f;
			chain.Lengths[1] = 2.0f;

			var positions = new Vector3[3];
			var rotations = new Quaternion[2];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[1], new Vector3(0f, 0f, 0.5f), "joint 1");
			AssertPosition(positions[2], new Vector3(0f, 0f, 2.5f), "end effector");
		}

		[Test]
		public void EmptyChain_EndEffectorAtRoot()
		{
			var chain = CreateChain(0);

			chain.RootPosition = new Vector3(4f, 5f, 6f);

			var positions = new Vector3[1];
			var rotations = new Quaternion[0];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(positions[0], new Vector3(4f, 5f, 6f), "root");

			AssertPosition(
				ForwardKinematics.GetEndEffectorPosition(chain),
				new Vector3(4f, 5f, 6f),
				"end effector of empty chain");
		}

		[Test]
		public void GetEndEffectorPosition_MatchesEvaluate()
		{
			var chain = CreateChain(4, 0.7f);

			chain.LocalRotations[0] = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(30f));
			chain.LocalRotations[1] = Quaternion.CreateFromAxisAngle(
				new Vector3(1f, 0f, 0f),
				NumericsHelpers.DegToRad(-45f));
			chain.LocalRotations[2] = Quaternion.CreateFromAxisAngle(
				Vector3.Normalize(new Vector3(1f, 1f, 0f)),
				NumericsHelpers.DegToRad(60f));

			var positions = new Vector3[5];
			var rotations = new Quaternion[4];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			AssertPosition(
				ForwardKinematics.GetEndEffectorPosition(chain),
				positions[4],
				"buffered vs unbuffered evaluation");
		}

		[Test]
		public void Evaluate_InvalidChainState_Throws()
		{
			var chain = CreateChain(2);

			// Break array length consistency.
			chain.Lengths = new float[3];

			var positions = new Vector3[3];
			var rotations = new Quaternion[2];

			Assert.Throws<System.InvalidOperationException>(
				() => ForwardKinematics.Evaluate(chain, positions, rotations));
		}

		[Test]
		public void Evaluate_WrongBufferSize_Throws()
		{
			var chain = CreateChain(2);

			var positions = new Vector3[2]; // must be 3
			var rotations = new Quaternion[2];

			Assert.Throws<System.ArgumentException>(
				() => ForwardKinematics.Evaluate(chain, positions, rotations));
		}
	}
}
