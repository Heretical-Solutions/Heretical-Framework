using NUnit.Framework;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class FabrikSolverTests
	{
		private const float POSITION_TOLERANCE = 1e-3f;

		private static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		[Test]
		public void ReachableTarget_Converges()
		{
			var chain = TestChains.CreateChain(3);

			var solver = new FabrikSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0.5f, 0.5f, 1.5f)),
				IKSolveSettings.Default);

			Assert.IsTrue(reached, "solver reports target reached");
			Assert.Less(
				solver.LastError,
				IKSolveSettings.Default.Tolerance,
				"end-effector error within tolerance");
			Assert.LessOrEqual(
				solver.LastIterationCount,
				IKSolveSettings.Default.MaxIterations,
				"iteration budget respected");

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(0.5f, 0.5f, 1.5f)),
				POSITION_TOLERANCE,
				"end effector at target");
		}

		[Test]
		public void UnreachableTarget_StretchesExactlyWithoutIterating()
		{
			var chain = TestChains.CreateChain(3);

			var solver = new FabrikSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 10f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached, "unreachable target must not report success");
			Assert.AreEqual(
				1,
				solver.LastIterationCount,
				"stretch case must not iterate");

			Vector3 endEffector = ForwardKinematics.GetEndEffectorPosition(chain);

			Assert.Less(
				Vector3.Distance(endEffector, new Vector3(0f, 0f, 3f)),
				POSITION_TOLERANCE,
				"chain must stretch straight toward the target");
		}

		[Test]
		public void UnreachableTarget_OffAxis_StretchesAlongLine()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new FabrikSolver();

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

		[Test]
		public void AlreadyAtTarget_ReturnsImmediately()
		{
			var chain = TestChains.CreateChain(2);

			var solver = new FabrikSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(0f, 0f, 2f)),
				IKSolveSettings.Default);

			Assert.IsTrue(reached);
			Assert.AreEqual(
				0,
				solver.LastIterationCount,
				"no iterations needed when already at target");
		}

		[Test]
		public void EmptyChain_ErrorMeasuredFromRoot()
		{
			var chain = TestChains.CreateChain(0);

			chain.RootPosition = new Vector3(1f, 0f, 0f);

			var solver = new FabrikSolver();

			bool reached = solver.Solve(
				ref chain,
				IKGoal.PositionOnly(new Vector3(4f, 0f, 0f)),
				IKSolveSettings.Default);

			Assert.IsFalse(reached);
			Assert.AreEqual(3f, solver.LastError, 1e-4f);
			Assert.AreEqual(0, solver.LastIterationCount);
		}

		[Test]
		public void Solve_IsDeterministic()
		{
			var chainA = TestChains.CreateChain(4, 0.7f);
			var chainB = TestChains.Clone(chainA);

			var goal = IKGoal.PositionOnly(new Vector3(1.2f, 0.8f, 0.9f));
			var settings = IKSolveSettings.Default;

			new FabrikSolver().Solve(ref chainA, goal, settings);
			new FabrikSolver().Solve(ref chainB, goal, settings);

			for (int i = 0; i < chainA.JointCount; i++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(chainA.LocalRotations[i], chainB.LocalRotations[i]),
					$"joint {i} differs between identical runs");
			}
		}

		[Test]
		public void HingeConstrainedChain_NeverViolatesLimits()
		{
			// All joints hinged about local X at +/- 45 degrees: bones must
			// stay in the YZ plane and twists must stay in range.
			var hinge = IKJointConstraint.Hinge(new Vector3(1f, 0f, 0f), -45f, 45f);

			var targets = new[]
			{
				new Vector3(0.3f, 0.4f, 0.5f),
				new Vector3(0.1f, -0.2f, 0.8f),
				new Vector3(-0.4f, 0.1f, 0.3f),
				new Vector3(0f, 0f, 1.9f)
			};

			foreach (var target in targets)
			{
				var chain = TestChains.CreateChain(4, 0.5f, hinge);

				new FabrikSolver().Solve(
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

					// Swing removal: bone direction must stay in the YZ plane.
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
		public void PoleHint_BiasesInteriorJoints()
		{
			// A bent initial pose so the chain is not collinear with the
			// target (otherwise the pole projection is degenerate).
			IKChainState CreateBentChain()
			{
				var chain = TestChains.CreateChain(3);

				chain.LocalRotations[0] = Quaternion.CreateFromAxisAngle(
					new Vector3(1f, 0f, 0f),
					NumericsHelpers.DegToRad(20f));

				return chain;
			}

			var goal = new IKGoal
			{
				Position = new Vector3(0f, 0f, 2f),
				HasPole = true,
				PolePosition = new Vector3(0f, 5f, 0f)
			};

			var chainUp = CreateBentChain();
			new FabrikSolver().Solve(ref chainUp, goal, IKSolveSettings.Default);

			var poleDown = goal;
			poleDown.PolePosition = new Vector3(0f, -5f, 0f);

			var chainDown = CreateBentChain();
			new FabrikSolver().Solve(ref chainDown, poleDown, IKSolveSettings.Default);

			float elbowUpY = TestChains.EvaluatePositions(chainUp)[1].Y;
			float elbowDownY = TestChains.EvaluatePositions(chainDown)[1].Y;

			Assert.Greater(
				elbowUpY,
				elbowDownY,
				"pole above must pull the elbow further up than pole below");
		}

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

			new FabrikSolver().Solve(ref chain, goal, IKSolveSettings.Default);

			Quaternion[] worldRotations = TestChains.EvaluateRotations(chain);

			float angleDeg = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(worldRotations[chain.JointCount - 1]) * goalRotation)));

			Assert.Less(
				angleDeg,
				1f,
				"end-effector world rotation must match the rotation goal");
		}

		[Test]
		public void RotationGoal_ZeroWeight_Ignored()
		{
			var chain = TestChains.CreateChain(2);

			var goal = new IKGoal
			{
				Position = new Vector3(0f, 0f, 1.5f),
				HasRotationGoal = true,
				Rotation = Quaternion.CreateFromAxisAngle(
					new Vector3(0f, 1f, 0f),
					NumericsHelpers.DegToRad(90f)),
				RotationWeight = 0f
			};

			var solver = new FabrikSolver();
			solver.Solve(ref chain, goal, IKSolveSettings.Default);

			Quaternion[] worldRotations = TestChains.EvaluateRotations(chain);

			float angleDeg = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(worldRotations[chain.JointCount - 1]) * goal.Rotation)));

			Assert.Greater(
				angleDeg,
				1f,
				"zero-weight rotation goal must not affect the chain");
		}

		[Test]
		public void InvalidChain_Throws()
		{
			var chain = TestChains.CreateChain(2);

			chain.Lengths = new float[5]; // break consistency

			var solver = new FabrikSolver();

			Assert.Throws<System.InvalidOperationException>(
				() => solver.Solve(
					ref chain,
					IKGoal.PositionOnly(Vector3.Zero),
					IKSolveSettings.Default));
		}

		[Test]
		public void ZeroLengthBones_ProduceNoNaN()
		{
			var chain = TestChains.CreateChain(3, 0f);

			var solver = new FabrikSolver();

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
		}
	}
}
