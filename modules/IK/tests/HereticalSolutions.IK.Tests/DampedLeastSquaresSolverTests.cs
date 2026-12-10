using NUnit.Framework;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class DampedLeastSquaresSolverTests
	{
		private const float POSITION_TOLERANCE = 1e-3f;

		private static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		[Test]
		public void ReachableTarget_Converges()
		{
			var chain = TestChains.CreateChain(3);

			var solver = new DampedLeastSquaresSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0.5f, 0.5f, 1.5f)),
				IKSolveSettings.Default);

			Assert.IsTrue(reached, $"error was {solver.LastError}");

			Assert.Less(
				Vector3.Distance(
					ForwardKinematics.GetEndEffectorPosition(chain),
					new Vector3(0.5f, 0.5f, 1.5f)),
				POSITION_TOLERANCE);
		}

		[Test]
		public void ReachableTarget_TenJoints_Converges()
		{
			var chain = TestChains.CreateChain(10, 0.3f);

			var solver = new DampedLeastSquaresSolver();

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
		public void FullStretch_SingularJacobian_NoNaN()
		{
			// Target straight along the fully stretched chain: the Jacobian
			// is singular (cross products of parallel vectors vanish).
			var chain = TestChains.CreateChain(4);

			var solver = new DampedLeastSquaresSolver();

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

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.IsFalse(NumericsHelpers.AnyNaN(endEffector), "NaN position");

			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(0f, 0f, 4f)),
				POSITION_TOLERANCE,
				"stretched chain should stay stretched");
		}

		[Test]
		public void TargetAtEndEffector_Stays()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new DampedLeastSquaresSolver();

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
			var hinge = IKJointConstraint.Hinge(new Vector3(1f, 0f, 0f), -45f, 45f);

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
					MaxIterations = 30,
					Tolerance = 0.001f,
					Weight = 1f
				};

				new DampedLeastSquaresSolver().Solve(
					ref chain,
					IKGoal.PositionOnly(target),
					settings);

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
				}
			}
		}

		[Test]
		public void HingeConstrainedChain_Converges()
		{
			// All joints hinge about X (planar chain in YZ), target in the
			// same plane: must converge.
			var hinge = IKJointConstraint.Hinge(new Vector3(1f, 0f, 0f), -170f, 170f);

			var chain = TestChains.CreateChain(3, 1f, hinge);

			var solver = new DampedLeastSquaresSolver();

			var settings = new IKSolveSettings
			{
				MaxIterations = 30,
				Tolerance = 0.001f,
				Weight = 1f
			};

			var target = new Vector3(0f, 1.0f, 1.5f);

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
		public void DampingBounds_AreRespected()
		{
			var solver = new DampedLeastSquaresSolver
			{
				Damping = 0.001f,
				MinDamping = 0.0001f,
				MaxDamping = 10f
			};

			Assert.AreEqual(0.001f, solver.Damping, 1e-9f);

			solver.DampingIncrease = 0.5f; // invalid, must clamp >= 1
			Assert.GreaterOrEqual(solver.DampingIncrease, 1f);

			solver.DampingDecrease = 2f; // invalid, must clamp <= 1
			Assert.LessOrEqual(solver.DampingDecrease, 1f);

			solver.Damping = -5f; // invalid, must clamp >= 0
			Assert.GreaterOrEqual(solver.Damping, 0f);
		}

		[Test]
		public void MaxStepDegrees_IsRespected()
		{
			var chain = TestChains.CreateChain(3);

			var initialLocals =
				(Quaternion[])chain.LocalRotations.Clone();

			var solver = new DampedLeastSquaresSolver
			{
				MaxStepDegrees = 5f
			};

			var settings = new IKSolveSettings
			{
				MaxIterations = 1,
				Tolerance = 0f,
				Weight = 1f
			};

			solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(1.5f, 1.5f, 0.5f)),
				settings);

			for (int i = 0; i < chain.JointCount; i++)
			{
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
		public void Solve_IsDeterministic()
		{
			var chainA = TestChains.CreateChain(4, 0.7f);
			var chainB = TestChains.Clone(chainA);

			var goal = IKGoal.PositionOnly(new Vector3(1.2f, 0.8f, 0.9f));
			var settings = IKSolveSettings.Default;

			new DampedLeastSquaresSolver().Solve(ref chainA, goal, settings);
			new DampedLeastSquaresSolver().Solve(ref chainB, goal, settings);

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

			var solver = new DampedLeastSquaresSolver();

			Assert.Throws<System.InvalidOperationException>(
				() => solver.Solve(
					ref chain,
					IKGoal.PositionOnly(Vector3.Zero),
					IKSolveSettings.Default));
		}
	}
}
