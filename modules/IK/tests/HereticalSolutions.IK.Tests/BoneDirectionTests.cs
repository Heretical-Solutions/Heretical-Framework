using NUnit.Framework;

using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	/// <summary>
	/// Chains whose rest bone directions do NOT point along local +Z
	/// (typical of real rigs, e.g. bones along local +X).
	/// </summary>
	[TestFixture]
	public class BoneDirectionTests
	{
		private const float POSITION_TOLERANCE = 1e-3f;

		private static IKChainState CreateChainWithBoneDirections(
			int jointCount,
			Vector3 boneDirection,
			float boneLength = 1f)
		{
			var chain = TestChains.CreateChain(jointCount, boneLength);

			chain.BoneDirectionsLocal = new Vector3[jointCount];

			for (int i = 0; i < jointCount; i++)
			{
				chain.BoneDirectionsLocal[i] = Vector3.Normalize(boneDirection);
			}

			return chain;
		}

		[Test]
		public void FK_BonesAlongLocalX_PositionsAlongX()
		{
			var chain = CreateChainWithBoneDirections(
				3,
				new Vector3(1f, 0f, 0f));

			var positions = TestChains.EvaluatePositions(chain);

			for (int i = 0; i < positions.Length; i++)
			{
				Assert.Less(
					Vector3.Distance(
						positions[i],
						new Vector3(i, 0f, 0f)),
					POSITION_TOLERANCE,
					$"position {i} should lie on the +X axis");
			}
		}

		[Test]
		public void FK_MixedBoneDirections_FollowDirections()
		{
			var chain = TestChains.CreateChain(2);

			chain.BoneDirectionsLocal = new[]
			{
				new Vector3(1f, 0f, 0f),
				new Vector3(0f, 1f, 0f)
			};

			var positions = TestChains.EvaluatePositions(chain);

			Assert.Less(
				Vector3.Distance(positions[1], new Vector3(1f, 0f, 0f)),
				POSITION_TOLERANCE);

			Assert.Less(
				Vector3.Distance(positions[2], new Vector3(1f, 1f, 0f)),
				POSITION_TOLERANCE);
		}

		[Test]
		public void Fabrik_ChainAlongX_Converges()
		{
			var chain = CreateChainWithBoneDirections(
				3,
				new Vector3(1f, 0f, 0f));

			var solver = new FabrikSolver();

			var target = new Vector3(1f, 1f, 1f);

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(target),
				IKSolveSettings.Default);

			Assert.IsTrue(reached, $"error was {solver.LastError}");

			Assert.Less(
				Vector3.Distance(
					ForwardKinematics.GetEndEffectorPosition(chain),
					target),
				POSITION_TOLERANCE);
		}

		[Test]
		public void BallSocket_WithXBone_SwingClampedAroundBone()
		{
			// Bone along +X, swing limited to 30 degrees. A 60 degree
			// deviation about the rest-frame Y axis must clamp to 30.
			var chain = CreateChainWithBoneDirections(
				1,
				new Vector3(1f, 0f, 0f));

			chain.Constraints[0] =
				IKJointConstraint.BallAndSocket(30f, 30f, -180f, 180f);

			Quaternion proposedLocal = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(60f));

			chain.LocalRotations[0] = ConstraintProjection.Clamp(
				proposedLocal,
				chain.RestLocalRotations[0],
				chain.Constraints[0],
				chain.GetBoneDirection(0));

			Vector3 boneDirection = Vector3.Transform(chain.GetBoneDirection(0), TestChains.EvaluateRotations(chain)[0]);

			float deflectionDeg = NumericsHelpers.RadToDeg(
				MathF.Acos(
					NumericsHelpers.Clamp(
						Vector3.Dot(
							boneDirection,
							new Vector3(1f, 0f, 0f)),
						-1f, 1f)));

			Assert.AreEqual(
				30f,
				deflectionDeg,
				0.5f,
				"swing about the bone must clamp to the cone");
		}

		[Test]
		public void Hinge_WithXBone_PlaneNormalAxis_BendsInPlane()
		{
			// Bone along +X in the XY plane. A hinge about the constraint-
			// frame axis corresponding to the rest-frame plane normal (+Z)
			// must bend the bone within the XY plane.
			//
			// For bone direction +X, the constraint frame rotation is
			// R = FromToRotation(+Z, +X) (+90 degrees about Y), and the
			// +Z plane normal maps to +X in the constraint frame.
			var chain = CreateChainWithBoneDirections(
				1,
				new Vector3(1f, 0f, 0f));

			Quaternion frame = ConstraintProjection.GetFrameRotation(
				chain.GetBoneDirection(0));

			Vector3 hingeAxisConstraint = NumericsHelpers.SafeNormalize(
				Vector3.Transform(new Vector3(0f, 0f, 1f), Quaternion.Inverse(frame)),
				new Vector3(1f, 0f, 0f));

			chain.Constraints[0] = IKJointConstraint.Hinge(
				hingeAxisConstraint,
				-45f,
				45f);

			// 90 degrees about the rest-frame plane normal -> clamp to 45.
			Quaternion proposedLocal = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 0f, 1f),
				NumericsHelpers.DegToRad(90f));

			chain.LocalRotations[0] = ConstraintProjection.Clamp(
				proposedLocal,
				chain.RestLocalRotations[0],
				chain.Constraints[0],
				chain.GetBoneDirection(0));

			Vector3 boneDirection = Vector3.Transform(chain.GetBoneDirection(0), TestChains.EvaluateRotations(chain)[0]);

			// Deflection from rest bone direction (+X) is 45 degrees.
			float deflectionDeg = NumericsHelpers.RadToDeg(
				MathF.Acos(
					NumericsHelpers.Clamp(
						Vector3.Dot(
							boneDirection,
							new Vector3(1f, 0f, 0f)),
						-1f, 1f)));

			Assert.AreEqual(45f, deflectionDeg, 0.5f);

			// The bone stayed in the XY plane (no Z component).
			Assert.AreEqual(0f, boneDirection.Z, 1e-3f);
		}

		[Test]
		public void Hinge_WithXBone_FabrikConstrainedSolve_StaysInPlane()
		{
			var chain = CreateChainWithBoneDirections(
				3,
				new Vector3(1f, 0f, 0f));

			for (int i = 0; i < chain.JointCount; i++)
			{
				Quaternion frame = ConstraintProjection.GetFrameRotation(
					chain.GetBoneDirection(i));

				Vector3 hingeAxis = NumericsHelpers.SafeNormalize(
					Vector3.Transform(new Vector3(0f, 0f, 1f), Quaternion.Inverse(frame)),
					new Vector3(1f, 0f, 0f));

				chain.Constraints[i] = IKJointConstraint.Hinge(
					hingeAxis,
					-170f,
					170f);
			}

			var target = new Vector3(1.5f, 1.5f, 0f);

			var solver = new FabrikSolver();

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(target),
				IKSolveSettings.Default);

			var positions = TestChains.EvaluatePositions(chain);

			for (int i = 0; i < positions.Length; i++)
			{
				Assert.AreEqual(
					0f,
					positions[i].Z,
					1e-2f,
					$"position {i} left the XY plane");
			}

			Assert.Less(
				Vector3.Distance(
					positions[chain.JointCount],
					target),
				0.05f,
				"end effector should reach the in-plane target");
		}
	}
}
