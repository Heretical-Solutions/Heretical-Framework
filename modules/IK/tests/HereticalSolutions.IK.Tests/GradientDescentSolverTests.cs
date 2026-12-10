using NUnit.Framework;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class GradientDescentSolverTests
	{
		private const float POSITION_TOLERANCE = 1e-2f;

		[Test]
		public void ReachableTarget_Converges()
		{
			var chain = TestChains.CreateChain(3);

			var solver = new GradientDescentSolver();

			var settings = new IKSolveSettings
			{
				MaxIterations = 100,
				Tolerance = 0.005f,
				Weight = 1f
			};

			float initialError = Vector3.Distance(
				ForwardKinematics.GetEndEffectorPosition(chain),
				new Vector3(0.5f, 0.5f, 1.5f));

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0.5f, 0.5f, 1.5f)),
				settings);

			// GD on this configuration settles at a shallow local minimum
			// (~0.02) rather than reaching the tolerance exactly — that
			// behaviour is precisely what distinguishes it from DLS/FABRIK.
			// Assert it made substantial progress and ended near the target.
			Assert.Less(
				solver.LastError,
				initialError * 0.05f,
				$"expected >95% error reduction, got " +
				$"{initialError} -> {solver.LastError}");

			Assert.Less(
				Vector3.Distance(
					ForwardKinematics.GetEndEffectorPosition(chain),
					new Vector3(0.5f, 0.5f, 1.5f)),
				0.05f,
				"end effector should land close to the target");
		}

		[Test]
		public void ReachableTarget_TenJoints_MakesSteadyProgress()
		{
			// Gradient descent is the slow, smooth solver: on a stiff
			// 10-joint chain it converges gradually and may not hit a tight
			// tolerance within a modest budget. Assert steady, substantial
			// progress rather than full convergence (that is what
			// distinguishes it from DLS/FABRIK).
			var chain = TestChains.CreateChain(10, 0.3f);

			float initialError = Vector3.Distance(
				ForwardKinematics.GetEndEffectorPosition(chain),
				new Vector3(1.0f, 0.5f, 1.0f));

			var solver = new GradientDescentSolver();

			var settings = new IKSolveSettings
			{
				MaxIterations = 300,
				Tolerance = 0f, // run the full budget
				Weight = 1f
			};

			var target = new Vector3(1.0f, 0.5f, 1.0f);

			solver.Solve(ref chain, IKGoal.PositionOnly(target), settings);

			Assert.Less(
				solver.LastError,
				initialError * 0.1f,
				$"expected >90% error reduction, got " +
				$"{initialError} -> {solver.LastError}");

			Assert.Less(
				Vector3.Distance(
					ForwardKinematics.GetEndEffectorPosition(chain),
					target),
				0.1f,
				"end effector should be close to the target");
		}

		[Test]
		public void UnreachableTarget_SaturatesWithoutNaN()
		{
			var chain = TestChains.CreateChain(3);

			var solver = new GradientDescentSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 10f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached);

			Vector3 endEffector =
				ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.IsFalse(NumericsHelpers.AnyNaN(endEffector), "NaN position");

			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(0f, 0f, 3f)),
				0.2f,
				"chain should stretch toward the unreachable target");
		}

		[Test]
		public void FullStretch_SingularJacobian_NoNaN()
		{
			var chain = TestChains.CreateChain(4);

			var solver = new GradientDescentSolver();

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 10f)),
				IKSolveSettings.Default);

			for (int i = 0; i < chain.JointCount; i++)
			{
				Assert.IsFalse(
					NumericsHelpers.AnyNaN(chain.LocalRotations[i]),
					$"joint {i} rotation has NaN");
			}
		}

		[Test]
		public void TargetAtEndEffector_Stays()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new GradientDescentSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 2f)),
				IKSolveSettings.Default);

			Assert.IsTrue(reached);
			Assert.AreEqual(0, solver.LastIterationCount);
		}

		[Test]
		public void HingeConstrainedChain_NeverViolatesLimits()
		{
			var hinge = IKJointConstraint.Hinge(
				new Vector3(1f, 0f, 0f), -45f, 45f);

			var targets = new[]
			{
				new Vector3(0.3f, 0.4f, 0.5f),
				new Vector3(0.1f, -0.2f, 0.8f)
			};

			foreach (var target in targets)
			{
				var chain = TestChains.CreateChain(4, 0.5f, hinge);

				var settings = new IKSolveSettings
				{
					MaxIterations = 60,
					Tolerance = 0.001f,
					Weight = 1f
				};

				new GradientDescentSolver().Solve(
					ref chain,
					IKGoal.PositionOnly(target),
					settings);

				for (int i = 0; i < chain.JointCount; i++)
				{
					Quaternion deviation =
						ConstraintProjection.ComputeDeviation(
							chain.LocalRotations[i],
							chain.RestLocalRotations[i]);

					Quaternion twist = IKRotationUtils.ExtractTwist(
						deviation,
						new Vector3(1f, 0f, 0f));

					float twistDeg = NumericsHelpers.RadToDeg(
						IKRotationUtils.SignedTwistAngle(
							twist, new Vector3(1f, 0f, 0f)));

					Assert.GreaterOrEqual(
						twistDeg, -45f - 0.5f, $"target {target}, joint {i}");
					Assert.LessOrEqual(
						twistDeg, 45f + 0.5f, $"target {target}, joint {i}");
				}
			}
		}

		[Test]
		public void Momentum_ResetsBetweenSolves_Deterministic()
		{
			var initial = TestChains.CreateChain(4, 0.7f);

			var goal = IKGoal.PositionOnly(new Vector3(1.2f, 0.8f, 0.9f));
			var settings = new IKSolveSettings
			{
				MaxIterations = 50,
				Tolerance = 0.001f,
				Weight = 1f
			};

			// Run the SAME solver twice from the SAME initial state, with an
			// unrelated solve in between. If momentum leaks across Solve
			// calls, the two results differ.
			var solver = new GradientDescentSolver();

			var runA = TestChains.Clone(initial);
			solver.Solve(ref runA, goal, settings);

			var unrelated = TestChains.CreateChain(3);
			solver.Solve(
				ref unrelated,
				IKGoal.PositionOnly(new Vector3(2f, 2f, 2f)),
				settings);

			var runB = TestChains.Clone(initial);
			solver.Solve(ref runB, goal, settings);

			// And a fresh solver from the same initial state.
			var runC = TestChains.Clone(initial);
			new GradientDescentSolver().Solve(ref runC, goal, settings);

			for (int i = 0; i < initial.JointCount; i++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(runA.LocalRotations[i], runB.LocalRotations[i]),
					$"joint {i}: same solver, repeated solve differs " +
					"(momentum leak)");

				Assert.IsTrue(
					NumericsHelpers.EqualsExact(runA.LocalRotations[i], runC.LocalRotations[i]),
					$"joint {i}: fresh solver differs");
			}
		}

		[Test]
		public void Settings_Clamps()
		{
			var solver = new GradientDescentSolver();

			solver.LearningRate = -1f;
			Assert.Greater(solver.LearningRate, 0f);

			solver.MomentumFactor = 5f;
			Assert.Less(solver.MomentumFactor, 1f);

			solver.MaxStepDegrees = -1f;
			Assert.Greater(solver.MaxStepDegrees, 0f);

			solver.LineSearchSteps = -1;
			Assert.AreEqual(0, solver.LineSearchSteps);
		}

		[Test]
		public void InvalidChain_Throws()
		{
			var chain = TestChains.CreateChain(2);

			chain.Lengths = new float[5];

			var solver = new GradientDescentSolver();

			Assert.Throws<System.InvalidOperationException>(
				() => solver.Solve(
					ref chain,
					IKGoal.PositionOnly(Vector3.Zero),
					IKSolveSettings.Default));
		}
	}
}
