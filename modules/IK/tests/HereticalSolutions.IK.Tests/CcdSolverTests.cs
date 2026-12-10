using NUnit.Framework;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class CcdSolverTests
	{
		private const float POSITION_TOLERANCE = 1e-3f;

		private static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		[Test]
		public void ReachableTarget_TwoJoints_Converges()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new CcdSolver();

			// Target closer to the chain's interior (not at the edge of reach)
			// so CCD converges within the iteration budget. (0.3, 0.3, 0.8) is
			// at distance ~0.91 from root — well within the 2.0 max reach.
			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0.3f, 0.3f, 0.8f)),
				IKSolveSettings.Default);

			Assert.IsTrue(reached);
			Assert.Less(solver.LastError, IKSolveSettings.Default.Tolerance);

			Assert.Less(
				Vector3.Distance(
					ForwardKinematics.GetEndEffectorPosition(chain),
					new Vector3(0.3f, 0.3f, 0.8f)),
				POSITION_TOLERANCE);
		}

		[Test]
		public void ReachableTarget_TenJoints_Converges()
		{
			var chain = TestChains.CreateChain(10, 0.3f);

			var solver = new CcdSolver();

			var settings = new IKSolveSettings
			{
				MaxIterations = 30,
				Tolerance = 0.001f,
				Weight = 1f
			};

			var target = new Vector3(1.0f, 0.5f, 1.0f);

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(target),
				settings);

			Assert.IsTrue(reached, $"error was {solver.LastError}");

			Assert.Less(
				Vector3.Distance(
					ForwardKinematics.GetEndEffectorPosition(chain),
					target),
				POSITION_TOLERANCE);
		}

		[Test]
		public void UnreachableTarget_SaturatesTowardTargetWithoutNaN()
		{
			var chain = TestChains.CreateChain(3);

			var solver = new CcdSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 10f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached);

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.IsFalse(NumericsHelpers.AnyNaN(endEffector), "NaN position");

			// CCD points every bone at the target when saturated.
			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(0f, 0f, 3f)),
				0.1f,
				"chain should stretch toward the unreachable target");
		}

		[Test]
		public void MaxStepDegrees_IsRespectedPerSweep()
		{
			var chain = TestChains.CreateChain(3);

			var initialLocals =
				(Quaternion[])chain.LocalRotations.Clone();

			var solver = new CcdSolver { MaxStepDegrees = 5f };

			var settings = new IKSolveSettings
			{
				MaxIterations = 1, // a single sweep
				Tolerance = 0f,
				Weight = 1f
			};

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(1.5f, 1.5f, 0.5f)),
				settings);

			for (int i = 0; i < chain.JointCount; i++)
			{
				// Conjugation preserves the rotation angle, so the local
				// change angle equals the applied world-space step angle.
				float stepDeg = NumericsHelpers.RadToDeg(
					IKRotationUtils.RotationAngle(
						(Quaternion.Inverse(initialLocals[i]) * chain.LocalRotations[i])));

				Assert.LessOrEqual(
					stepDeg,
					5f + 0.01f,
					$"joint {i} exceeded the per-step clamp");
			}
		}

		[Test]
		public void JointWeights_BiasPosture()
		{
			var goal = IKGoal.PositionOnly(new Vector3(1.0f, 0.5f, 1.0f));

			var settings = new IKSolveSettings
			{
				MaxIterations = 20,
				Tolerance = 0.0001f,
				Weight = 1f
			};

			// Root-heavy: root rotates fully, others barely move.
			var rootHeavy = TestChains.CreateChain(3);
			var solverA = new CcdSolver
			{
				JointWeights = new[] { 1f, 0.05f, 0.05f }
			};
			solverA.Solve(ref rootHeavy, goal, settings);

			// Tip-heavy: tip joints rotate fully, root barely moves.
			var tipHeavy = TestChains.CreateChain(3);
			var solverB = new CcdSolver
			{
				JointWeights = new[] { 0.05f, 1f, 1f }
			};
			solverB.Solve(ref tipHeavy, goal, settings);

			float rootRotationA = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(rootHeavy.LocalRotations[0]));

			float rootRotationB = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(tipHeavy.LocalRotations[0]));

			Assert.Greater(
				rootRotationA,
				rootRotationB + 1f,
				"root-weighted solve should rotate the root more " +
				$"({rootRotationA} vs {rootRotationB})");
		}

		[Test]
		public void HingeConstrainedChain_NeverViolatesLimits()
		{
			var hinge = IKJointConstraint.Hinge(new Vector3(1f, 0f, 0f), -45f, 45f);

			var targets = new[]
			{
				new Vector3(0.3f, 0.4f, 0.5f),
				new Vector3(0.1f, -0.2f, 0.8f),
				new Vector3(0f, 0f, 1.9f)
			};

			foreach (var target in targets)
			{
				var chain = TestChains.CreateChain(4, 0.5f, hinge);

				new CcdSolver().Solve(
					ref chain,
					IKGoal.PositionOnly(target),
					IKSolveSettings.Default);

				Quaternion[] worldRotations =
					TestChains.EvaluateRotations(chain);

				for (int i = 0; i < chain.JointCount; i++)
				{
					Quaternion deviation = ConstraintProjection.ComputeDeviation(
						chain.LocalRotations[i],
						chain.RestLocalRotations[i]);

					Quaternion twist = IKRotationUtils.ExtractTwist(
						deviation,
						new Vector3(1f, 0f, 0f));

					float twistDeg = NumericsHelpers.RadToDeg(
						IKRotationUtils.SignedTwistAngle(twist, new Vector3(1f, 0f, 0f)));

					Assert.GreaterOrEqual(
						twistDeg, -45f - 0.5f, $"target {target}, joint {i}");
					Assert.LessOrEqual(
						twistDeg, 45f + 0.5f, $"target {target}, joint {i}");

					Vector3 boneDir = Vector3.Transform(BoneAxis, worldRotations[i]);

					Assert.AreEqual(
						0f,
						boneDir.X,
						1e-2f,
						$"target {target}, joint {i}: bone left the hinge plane");
				}
			}
		}

		[Test]
		public void Solve_IsDeterministic()
		{
			var chainA = TestChains.CreateChain(4, 0.7f);
			var chainB = TestChains.Clone(chainA);

			var goal = IKGoal.PositionOnly(new Vector3(1.2f, 0.8f, 0.9f));
			var settings = IKSolveSettings.Default;

			new CcdSolver().Solve(ref chainA, goal, settings);
			new CcdSolver().Solve(ref chainB, goal, settings);

			for (int i = 0; i < chainA.JointCount; i++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(chainA.LocalRotations[i], chainB.LocalRotations[i]),
					$"joint {i} differs between identical runs");
			}
		}

		[Test]
		public void InvalidChain_Throws()
		{
			var chain = TestChains.CreateChain(2);

			chain.Lengths = new float[5];

			var solver = new CcdSolver();

			Assert.Throws<System.InvalidOperationException>(
				() => solver.Solve(
					ref chain,
					IKGoal.PositionOnly(Vector3.Zero),
					IKSolveSettings.Default));
		}

		[Test]
		public void EmptyChain_Handled()
		{
			var chain = TestChains.CreateChain(0);

			var solver = new CcdSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(1f, 0f, 0f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached);
			Assert.AreEqual(1f, solver.LastError, 1e-4f);
		}
	}
}
