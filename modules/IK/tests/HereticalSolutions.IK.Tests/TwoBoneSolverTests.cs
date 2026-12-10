using NUnit.Framework;

using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class TwoBoneSolverTests
	{
		private const float POSITION_TOLERANCE = 1e-3f;

		private const float ANGLE_TOLERANCE_DEG = 0.5f;

		private static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		// ---------------------------------------------------------------
		// Helpers
		// ---------------------------------------------------------------

		private static float TwistAngleDeg(
			Quaternion rest,
			Quaternion local,
			Vector3 axis)
		{
			Vector3 unitAxis = Vector3.Normalize(axis);

			Quaternion deviation = ConstraintProjection.ComputeDeviation(
				local,
				rest);

			Quaternion twist = IKRotationUtils.ExtractTwist(
				deviation,
				unitAxis);

			return NumericsHelpers.RadToDeg(
				IKRotationUtils.SignedTwistAngle(twist, unitAxis));
		}

		private static Vector3 RandomUnitVector(System.Random random)
		{
			while (true)
			{
				var v = new Vector3(
					(float)(random.NextDouble() * 2.0 - 1.0),
					(float)(random.NextDouble() * 2.0 - 1.0),
					(float)(random.NextDouble() * 2.0 - 1.0));

				if (v.LengthSquared() > 1e-3f)
				{
					return Vector3.Normalize(v);
				}
			}
		}

		private static Quaternion RandomRotation(System.Random random)
		{
			return Quaternion.CreateFromAxisAngle(
				RandomUnitVector(random),
				(float)(random.NextDouble() * 2.0 * MathF.PI - MathF.PI));
		}

		// ---------------------------------------------------------------
		// Reachable
		// ---------------------------------------------------------------

		[Test]
		public void ReachableTargets_Converge()
		{
			var targets = new[]
			{
				new Vector3(0.5f, 0.5f, 1.5f),
				new Vector3(0f, 0f, 1.9f),
				new Vector3(1f, 0f, 1f),
				new Vector3(0.3f, 0.4f, 0.5f)
			};

			foreach (var target in targets)
			{
				var chain = TestChains.CreateChain(2);

				var solver = new TwoBoneSolver();

				bool reached = solver.Solve(
					ref chain,
					IKGoal.PositionOnly(target),
					IKSolveSettings.Default);

				Assert.IsTrue(reached, $"target {target}: solver reports reached");
				Assert.Less(
					solver.LastError,
					IKSolveSettings.Default.Tolerance,
					$"target {target}: end-effector error within tolerance");

				Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

				Assert.Less(
					Vector3.Distance(endEffector, target),
					POSITION_TOLERANCE,
					$"target {target}: end effector at target");
			}
		}

		[Test]
		public void ReachableTarget_IterationCountIsOne()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new TwoBoneSolver();

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0.5f, 0.5f, 1.5f)),
				IKSolveSettings.Default);

			Assert.AreEqual(1, solver.LastIterationCount);
		}

		// ---------------------------------------------------------------
		// Unreachable
		// ---------------------------------------------------------------

		[Test]
		public void UnreachableTarget_StretchesFully()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new TwoBoneSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 10f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached, "unreachable target must not report success");
			Assert.AreEqual(1, solver.LastIterationCount);

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(0f, 0f, 2f)),
				POSITION_TOLERANCE,
				"chain must stretch to its full reach toward the target");

			Assert.AreEqual(8f, solver.LastError, 1e-3f);
		}

		[Test]
		public void UnreachableTarget_OffAxis_StretchesAlongLine()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new TwoBoneSolver();

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(10f, 0f, 0f)),
				IKSolveSettings.Default);

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(2f, 0f, 0f)),
				POSITION_TOLERANCE,
				"chain must stretch along the root-to-target line");
		}

		// ---------------------------------------------------------------
		// Already at target
		// ---------------------------------------------------------------

		[Test]
		public void AlreadyAtTarget_EarlyOutStable()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new TwoBoneSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 2f)),
				IKSolveSettings.Default);

			Assert.IsTrue(reached);
			Assert.AreEqual(0, solver.LastIterationCount);
			Assert.AreEqual(0f, solver.LastError, 1e-4f);

			for (int i = 0; i < chain.JointCount; i++)
			{
				Assert.IsFalse(
					NumericsHelpers.AnyNaN(chain.LocalRotations[i]),
					$"joint {i} rotation has NaN");
			}
		}

		// ---------------------------------------------------------------
		// Pole
		// ---------------------------------------------------------------

		[Test]
		public void PoleHint_ChangesBendDirection()
		{
			var target = new Vector3(0f, 0f, 1.5f);

			var poleUp = IKGoal.PositionAndPole(target, new Vector3(0f, 5f, 0f));
			var poleDown = IKGoal.PositionAndPole(target, new Vector3(0f, -5f, 0f));

			var chainUp = TestChains.CreateChain(2);
			var chainDown = TestChains.CreateChain(2);

			var solverUp = new TwoBoneSolver();
			var solverDown = new TwoBoneSolver();

			Assert.IsTrue(solverUp.Solve(ref chainUp, poleUp, IKSolveSettings.Default));
			Assert.IsTrue(solverDown.Solve(ref chainDown, poleDown, IKSolveSettings.Default));

			Vector3 midUp = TestChains.EvaluatePositions(chainUp)[1];
			Vector3 midDown = TestChains.EvaluatePositions(chainDown)[1];

			Assert.Greater(
				midUp.Y,
				midDown.Y,
				"pole above must bend the chain opposite to pole below");

			Vector3 endUp = ForwardKinematics.GetEndEffectorPosition(chainUp);
			Vector3 endDown = ForwardKinematics.GetEndEffectorPosition(chainDown);

			Assert.Less(Vector3.Distance(endUp, target), POSITION_TOLERANCE);
			Assert.Less(Vector3.Distance(endDown, target), POSITION_TOLERANCE);
		}

		// ---------------------------------------------------------------
		// Constraints
		// ---------------------------------------------------------------

		[Test]
		public void HingeConstrainedChain_NeverViolatesLimits()
		{
			var random = new System.Random(12345);

			for (int iteration = 0; iteration < 500; iteration++)
			{
				Vector3 axis = RandomUnitVector(random);

				float minAngle = (float)(random.NextDouble() * 340.0 - 170.0);
				float maxAngle = (float)(random.NextDouble() * 340.0 - 170.0);

				if (minAngle > maxAngle)
				{
					(minAngle, maxAngle) = (maxAngle, minAngle);
				}

				var hinge = IKJointConstraint.Hinge(axis, minAngle, maxAngle);

				var chain = TestChains.CreateChain(2, 0.8f, hinge);

				// Start from constrained poses so an early-out (target
				// already reached) cannot leave an out-of-limits chain.
				for (int i = 0; i < chain.JointCount; i++)
				{
					chain.LocalRotations[i] = ConstraintProjection.Clamp(
						RandomRotation(random),
						chain.RestLocalRotations[i],
						chain.Constraints[i],
						chain.GetBoneDirection(i));
				}

				var target = new Vector3(
					(float)(random.NextDouble() * 2.0 - 1.0),
					(float)(random.NextDouble() * 2.0 - 1.0),
					(float)(random.NextDouble() * 2.0 - 1.0)) * 1.6f;

				var solver = new TwoBoneSolver();

				solver.Solve(
					ref chain,
					IKGoal.PositionOnly(target),
					IKSolveSettings.Default);

				for (int i = 0; i < chain.JointCount; i++)
				{
					Assert.IsFalse(
						NumericsHelpers.AnyNaN(chain.LocalRotations[i]),
						$"iteration {iteration}, joint {i}: rotation has NaN");

					float twistDeg = TwistAngleDeg(
						chain.RestLocalRotations[i],
						chain.LocalRotations[i],
						axis);

					Assert.GreaterOrEqual(
						twistDeg,
						minAngle - ANGLE_TOLERANCE_DEG,
						$"iteration {iteration}, joint {i}: twist below min");
					Assert.LessOrEqual(
						twistDeg,
						maxAngle + ANGLE_TOLERANCE_DEG,
						$"iteration {iteration}, joint {i}: twist above max");
				}

				Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

				Assert.IsFalse(
					NumericsHelpers.AnyNaN(endEffector),
					$"iteration {iteration}: end effector has NaN");
			}
		}

		// ---------------------------------------------------------------
		// Rotation goal
		// ---------------------------------------------------------------

		[Test]
		public void RotationGoal_FullWeight_MatchesOrientation()
		{
			var chain = TestChains.CreateChain(2);

			Quaternion goalRotation = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(90f));

			var goal = new IKGoal
			{
				Position = new Vector3(0f, 0f, 1.5f),
				HasRotationGoal = true,
				Rotation = goalRotation,
				RotationWeight = 1f
			};

			var solver = new TwoBoneSolver();

			solver.Solve(ref chain, goal, IKSolveSettings.Default);

			Assert.AreEqual(2, solver.LastIterationCount);

			Quaternion[] worldRotations = TestChains.EvaluateRotations(chain);

			float angleDeg = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(worldRotations[chain.JointCount - 1]) * goalRotation)));

			Assert.Less(
				angleDeg,
				1f,
				"end-effector world rotation must match the rotation goal");
		}

		// ---------------------------------------------------------------
		// Determinism
		// ---------------------------------------------------------------

		[Test]
		public void Solve_IsDeterministic()
		{
			var chainA = TestChains.CreateChain(2, 0.7f);
			var chainB = TestChains.Clone(chainA);

			var goal = IKGoal.PositionOnly(new Vector3(0.6f, 0.4f, 0.9f));
			var settings = IKSolveSettings.Default;

			new TwoBoneSolver().Solve(ref chainA, goal, settings);
			new TwoBoneSolver().Solve(ref chainB, goal, settings);

			for (int i = 0; i < chainA.JointCount; i++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(chainA.LocalRotations[i], chainB.LocalRotations[i]),
					$"joint {i} differs between identical runs");
			}
		}

		// ---------------------------------------------------------------
		// Invalid chains
		// ---------------------------------------------------------------

		[Test]
		public void OneJointChain_ReturnsFalseWithoutModifying()
		{
			AssertInvalidChainLeavesStateUnchanged(TestChains.CreateChain(1));
		}

		[Test]
		public void ThreeJointChain_ReturnsFalseWithoutModifying()
		{
			AssertInvalidChainLeavesStateUnchanged(TestChains.CreateChain(3));
		}

		private static void AssertInvalidChainLeavesStateUnchanged(
			IKChainState chain)
		{
			var original = TestChains.Clone(chain);

			var solver = new TwoBoneSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(1f, 1f, 1f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached, "wrong joint count must not report success");
			Assert.AreEqual(0, solver.LastIterationCount);

			for (int i = 0; i < chain.JointCount; i++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						chain.LocalRotations[i],
						original.LocalRotations[i]),
					$"joint {i} must be left unmodified");
			}
		}

		[Test]
		public void MalformedChain_Throws()
		{
			var chain = TestChains.CreateChain(2);

			chain.Lengths = new float[5]; // break consistency

			var solver = new TwoBoneSolver();

			Assert.Throws<InvalidOperationException>(
				() => solver.Solve(
					ref chain,
					IKGoal.PositionOnly(Vector3.Zero),
					IKSolveSettings.Default));
		}

		// ---------------------------------------------------------------
		// Degenerate geometry
		// ---------------------------------------------------------------

		[Test]
		public void ZeroLengthBones_ProduceNoNaN()
		{
			var chain = TestChains.CreateChain(2, 0f);

			var solver = new TwoBoneSolver();

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(1f, 1f, 1f)),
				IKSolveSettings.Default);

			for (int i = 0; i < chain.JointCount; i++)
			{
				Assert.IsFalse(
					NumericsHelpers.AnyNaN(chain.LocalRotations[i]),
					$"joint {i} rotation has NaN");
			}

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.IsFalse(
				NumericsHelpers.AnyNaN(endEffector),
				"end effector has NaN");
		}

		[Test]
		public void TargetAtRoot_ProducesNoNaN()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new TwoBoneSolver();

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(Vector3.Zero),
				IKSolveSettings.Default);

			for (int i = 0; i < chain.JointCount; i++)
			{
				Assert.IsFalse(
					NumericsHelpers.AnyNaN(chain.LocalRotations[i]),
					$"joint {i} rotation has NaN");
			}
		}
	}
}
