using NUnit.Framework;

using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	/// <summary>
	/// Regression tests for the transform read-back / write-back feedback
	/// loop. These simulate what <c>AIKSolverComponent</c> does every frame:
	/// read transforms into the chain, solve, write the solved state back.
	/// A correct loop must be a fixed point once the target is reached —
	/// the chain must not drift, spin, or flicker when the target stops
	/// moving.
	/// </summary>
	[TestFixture]
	public class SolveStabilityTests
	{
		private static IKChainState MakeChain(
			int jointCount,
			Vector3 boneDirectionWorld,
			bool hingeAboutZ)
		{
			var chain = new IKChainState
			{
				RootPosition = Vector3.Zero,
				RootRotation = Quaternion.Identity,
				RestLocalRotations = new Quaternion[jointCount],
				LocalRotations = new Quaternion[jointCount],
				Lengths = new float[jointCount],
				Constraints = new IKJointConstraint[jointCount],
				BoneDirectionsLocal = new Vector3[jointCount]
			};

			for (int i = 0; i < jointCount; i++)
			{
				chain.RestLocalRotations[i] = Quaternion.Identity;
				chain.LocalRotations[i] = Quaternion.Identity;
				chain.Lengths[i] = 1f;
				chain.BoneDirectionsLocal[i] = boneDirectionWorld;

				if (hingeAboutZ)
				{
					var frame = ConstraintProjection.GetFrameRotation(
						boneDirectionWorld);

					Vector3 axis = NumericsHelpers.SafeNormalize(
						Vector3.Transform(new Vector3(0f, 0f, 1f), Quaternion.Inverse(frame)),
						new Vector3(1f, 0f, 0f));

					chain.Constraints[i] =
						IKJointConstraint.Hinge(axis, -180f, 180f);
				}
				else
				{
					chain.Constraints[i] = IKJointConstraint.Free;
				}
			}

			return chain;
		}

		private static Vector3[] EvaluatePositions(in IKChainState chain)
		{
			var positions = new Vector3[chain.JointCount + 1];
			var rotations = new Quaternion[chain.JointCount];

			ForwardKinematics.Evaluate(chain, positions, rotations);

			return positions;
		}

		private static float MaxRotationDelta(
			Quaternion[] a,
			Quaternion[] b)
		{
			float max = 0f;

			for (int i = 0; i < a.Length; i++)
			{
				float degrees = NumericsHelpers.RadToDeg(
					IKRotationUtils.RotationAngle(
						(Quaternion.Inverse(a[i]) * b[i])));

				max = MathF.Max(max, degrees);
			}

			return max;
		}

		/// <summary>
		/// Runs the full component-loop: reach a target, then hold the target
		/// at the reached end-effector position for many frames. Returns the
		/// maximum per-frame joint rotation during the hold phase.
		/// </summary>
		private static float MeasureHoldDrift(
			IIKSolver solver,
			bool hingeAboutZ,
			Vector3 reachTarget)
		{
			var chain = MakeChain(3, new Vector3(0f, 1f, 0f), hingeAboutZ);

			var settings = new IKSolveSettings
			{
				MaxIterations = 20,
				Tolerance = 0.01f,
				Weight = 1f
			};

			// Reach the target (settle phase).
			for (int frame = 0; frame < 60; frame++)
			{
				solver.Solve(
					ref chain,
					IKGoal.PositionOnly(reachTarget),
					settings);
			}

			// Hold at the reached position.
			Vector3 holdTarget =
				ForwardKinematics.GetEndEffectorPosition(chain);

			float maxDrift = 0f;

			for (int frame = 0; frame < 120; frame++)
			{
				var previousRotations =
					(Quaternion[])chain.LocalRotations.Clone();

				solver.Solve(
					ref chain,
					IKGoal.PositionOnly(holdTarget),
					settings);

				maxDrift = MathF.Max(
					maxDrift,
					MaxRotationDelta(
						previousRotations,
						chain.LocalRotations));
			}

			return maxDrift;
		}

		[Test]
		public void Fabrik_HeldAtTarget_DoesNotDrift()
		{
			float drift = MeasureHoldDrift(
				new FabrikSolver(),
				false,
				new Vector3(1.5f, 1.5f, 0.5f));

			Assert.Less(
				drift, 0.1f,
				$"FABRIK drifted {drift} deg/frame while held");
		}

		[Test]
		public void Ccd_HeldAtTarget_DoesNotDrift()
		{
			float drift = MeasureHoldDrift(
				new CcdSolver(),
				false,
				new Vector3(1.5f, 1.5f, 0.5f));

			Assert.Less(
				drift, 0.5f,
				$"CCD drifted {drift} deg/frame while held");
		}

		[Test]
		public void GradientDescent_HeldAtTarget_DoesNotDrift()
		{
			float drift = MeasureHoldDrift(
				new GradientDescentSolver(),
				false,
				new Vector3(1.5f, 1.5f, 0.5f));

			Assert.Less(
				drift, 1f,
				$"GradientDescent drifted {drift} deg/frame while held");
		}

		[Test]
		public void DampedLeastSquares_HeldAtTarget_DoesNotDrift()
		{
			// This is the "3D rig spins when target set to current position"
			// regression: DLS must not rotate joints once the position error
			// is below tolerance.
			float drift = MeasureHoldDrift(
				new DampedLeastSquaresSolver(),
				false,
				new Vector3(1.5f, 1.5f, 0.5f));

			Assert.Less(
				drift, 0.5f,
				$"DLS drifted {drift} deg/frame while held");
		}

		[Test]
		public void HingeChain_HeldAtTarget_StaysPlanar()
		{
			// 2D regression: held target must not push the chain out of plane.
			var chain = MakeChain(3, new Vector3(0f, 1f, 0f), true);

			var settings = new IKSolveSettings
			{
				MaxIterations = 20,
				Tolerance = 0.01f,
				Weight = 1f
			};

			var solver = new FabrikSolver();

			for (int frame = 0; frame < 60; frame++)
			{
				solver.Solve(
					ref chain,
					IKGoal.PositionOnly(new Vector3(1.5f, 1.5f, 0f)),
					settings);
			}

			Vector3 holdTarget =
				ForwardKinematics.GetEndEffectorPosition(chain);

			for (int frame = 0; frame < 60; frame++)
			{
				solver.Solve(
					ref chain,
					IKGoal.PositionOnly(holdTarget),
					settings);

				var positions = EvaluatePositions(chain);

				for (int i = 0; i < positions.Length; i++)
				{
					Assert.AreEqual(
						0f,
						positions[i].Z,
						1e-3f,
						$"position {i} left the XY plane during hold");
				}
			}
		}
	}
}
