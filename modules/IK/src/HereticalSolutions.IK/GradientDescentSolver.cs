using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Gradient descent solver with an analytic gradient and momentum.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The descent direction is the analytic gradient of the squared
	/// end-effector error, <c>-J^T e</c> (the Jacobian-transpose step) —
	/// exact, and requiring no finite-difference sampling or chain
	/// save/restore, unlike classic numerical gradient descent.
	/// </para>
	/// <para>
	/// Per iteration:
	/// 1. build the analytic Jacobian (same columns as DLS),
	/// 2. compute the gradient direction per joint axis,
	/// 3. apply momentum (heavy-ball),
	/// 4. take a backtracking line-search step along the direction,
	/// 5. clamp per-step angle and project through joint constraints.
	/// </para>
	/// <para>
	/// Compared to <see cref="DampedLeastSquaresSolver"/> this is cheaper per
	/// iteration (no matrix assembly/inversion) and explores more
	/// (momentum), at the cost of slower and less stable convergence near
	/// singularities. Choose DLS for quality, CCD for robustness, FABRIK for
	/// speed; this solver is the smooth, exploratory alternative.
	/// </para>
	/// <para>
	/// Deterministic for identical inputs (momentum is reset at the start of
	/// each <see cref="Solve"/>), allocates only when the chain size
	/// changes, NOT thread-safe.
	/// </para>
	/// </remarks>
	public class GradientDescentSolver : IIKSolver
	{
		private Vector3[] worldPositions;

		private Quaternion[] worldRotations;

		private Vector3[] jacobianColumns;

		private int[] columnJointIndex;

		private Vector3[] columnAxes;

		private float[] gradient;

		private float[] momentum;

		private Quaternion[] lineSearchBackup;

		// ---------------------------------------------------------------
		// Settings
		// ---------------------------------------------------------------

		private float learningRate = 1f;

		private float momentumFactor = 0.5f;

		private float maxStepDegrees = 45f;

		private int lineSearchSteps = 6;

		/// <summary>
		/// Base step size multiplier. Adapted per iteration by the
		/// backtracking line search. Must be positive.
		/// </summary>
		public float LearningRate
		{
			get => learningRate;
			set => learningRate = MathF.Max(0.0001f, value);
		}

		/// <summary>
		/// Heavy-ball momentum factor in [0, 1). Higher values smooth the
		/// trajectory and help escape shallow local minima, at the cost of
		/// overshoot.
		/// </summary>
		public float MomentumFactor
		{
			get => momentumFactor;
			set => momentumFactor = NumericsHelpers.Clamp(value, 0f, 0.99f);
		}

		/// <summary>
		/// Maximum rotation applied to a single joint per iteration,
		/// in degrees.
		/// </summary>
		public float MaxStepDegrees
		{
			get => maxStepDegrees;
			set => maxStepDegrees = MathF.Max(0.01f, value);
		}

		/// <summary>
		/// Number of backtracking halvings tried per iteration before
		/// accepting the best step found. 0 disables line search.
		/// </summary>
		public int LineSearchSteps
		{
			get => lineSearchSteps;
			set => lineSearchSteps = System.Math.Max(0, value);
		}

		// ---------------------------------------------------------------
		// IIKSolver
		// ---------------------------------------------------------------

		/// <inheritdoc/>
		public int LastIterationCount { get; private set; }

		/// <inheritdoc/>
		public float LastError { get; private set; }

		/// <inheritdoc/>
		public bool Solve(
			ref IKChainState chain,
			in IKGoal goal,
			in IKSolveSettings settings)
		{
			if (!chain.IsValid)
			{
				throw new InvalidOperationException(
					"IKChainState is invalid (missing or mismatched arrays)");
			}

			int jointCount = chain.JointCount;

			if (jointCount == 0)
			{
				LastIterationCount = 0;
				LastError = Vector3.Distance(chain.RootPosition, goal.Position);

				return LastError <= settings.Tolerance;
			}

			int columnCount = CountColumns(ref chain, jointCount);

			EnsureCapacity(jointCount, columnCount);

			Vector3 target = goal.Position;

			// Deterministic: momentum does not persist across Solve calls.
			for (int c = 0; c < columnCount; c++)
			{
				momentum[c] = 0f;
			}

			ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

			float error = Vector3.Distance(worldPositions[jointCount], target);

			float rate = learningRate;

			int iteration = 0;

			while (iteration < settings.MaxIterations
				&& error > settings.Tolerance)
			{
				iteration++;

				BuildJacobian(ref chain, jointCount, target);

				// Analytic gradient of squared error: -J^T e. Descent
				// direction is the negative gradient => +J^T e.
				Vector3 errorVector = target - worldPositions[jointCount];

				for (int c = 0; c < columnCount; c++)
				{
					float rawGradient = Vector3.Dot(
						jacobianColumns[c],
						errorVector);

					// Heavy-ball momentum: the step is the current gradient
					// plus a decaying fraction of the *previous committed
					// step*. Stored separately from the trial gradient so
					// rejected line-search steps do not contaminate it.
					float step = rawGradient
						+ momentumFactor * momentum[c];

					gradient[c] = step;
				}

				// Normalize the direction to unit length. Gradient magnitude
				// carries the (ill-conditioned, distance/length-dependent)
				// scale; we only want its direction. The line search then
				// picks the magnitude along this direction. This makes
				// LearningRate roughly "radians of total joint rotation per
				// iteration", stable across chain sizes and distances.
				float gradientLengthSq = 0f;

				for (int c = 0; c < columnCount; c++)
				{
					gradientLengthSq += gradient[c] * gradient[c];
				}

				float autoScale = gradientLengthSq > 1e-12f
					? 1f / MathF.Sqrt(gradientLengthSq)
					: 0f;

				// Backtracking line search along the descent direction.
				float acceptedError = StepWithLineSearch(
					ref chain,
					jointCount,
					columnCount,
					target,
					error,
					autoScale);

				error = acceptedError;
			}

			LastIterationCount = iteration;
			LastError = error;

			RotationGoal.Apply(ref chain, goal);

			return error <= settings.Tolerance;
		}

		// ---------------------------------------------------------------
		// Line search
		// ---------------------------------------------------------------

		private float StepWithLineSearch(
			ref IKChainState chain,
			int jointCount,
			int columnCount,
			Vector3 target,
			float currentError,
			float autoScale)
		{
			SaveState(ref chain, jointCount);

			float bestError = currentError;
			float bestScale = -1f;

			// Try the auto-scaled step, then halve it a few times
			// (backtracking) AND double it a few times (growth), so the
			// effective step can adapt both down (overshoot) and up
			// (cautious) relative to the nominal rate.
			float baseScale = learningRate * autoScale;

			// Offsets in powers of two, largest first so growth is explored.
			// e.g. steps=4 -> factors 8,4,2,1,0.5,0.25,0.125,0.0625
			int totalAttempts = (lineSearchSteps * 2) + 1;

			for (int attempt = 0; attempt < totalAttempts; attempt++)
			{
				int power = lineSearchSteps - attempt;

				float factor = MathF.Pow(2f, power);

				RestoreState(ref chain, jointCount);

				ApplyGradientStep(
					ref chain,
					jointCount,
					columnCount,
					baseScale * factor);

				ForwardKinematics.Evaluate(
					chain,
					worldPositions,
					worldRotations);

				float error = Vector3.Distance(
					worldPositions[jointCount],
					target);

				if (error < bestError - 1e-9f)
				{
					bestError = error;
					bestScale = baseScale * factor;
				}
			}

			if (bestScale < 0f)
			{
				// No step improved: revert to the saved state.
				RestoreState(ref chain, jointCount);

				ForwardKinematics.Evaluate(
					chain,
					worldPositions,
					worldRotations);

				return currentError;
			}

			// Commit the best step found. Momentum records the *committed*
			// step (gradient direction times accepted scale relative to the
			// nominal rate), so rejected trial steps never feed back.
			RestoreState(ref chain, jointCount);

			ApplyGradientStep(
				ref chain,
				jointCount,
				columnCount,
				bestScale);

			ForwardKinematics.Evaluate(
				chain,
				worldPositions,
				worldRotations);

			float commitRatio = baseScale > 1e-12f
				? bestScale / baseScale
				: 1f;

			for (int c = 0; c < columnCount; c++)
			{
				momentum[c] = gradient[c] * commitRatio;
			}

			return bestError;
		}

		private void ApplyGradientStep(
			ref IKChainState chain,
			int jointCount,
			int columnCount,
			float rate)
		{
			float maxStep = NumericsHelpers.DegToRad(maxStepDegrees);

			// Accumulate per-joint rotation from all its columns.
			for (int i = 0; i < jointCount; i++)
			{
				jointDeltaBuffer[i] = Quaternion.Identity;
			}

			for (int c = 0; c < columnCount; c++)
			{
				float angle = gradient[c] * rate;

				if (MathF.Abs(angle) < 1e-12f)
				{
					continue;
				}

				int jointIndex = columnJointIndex[c];

				jointDeltaBuffer[jointIndex] = Quaternion.Normalize(
					(Quaternion.CreateFromAxisAngle(columnAxes[c], angle) * jointDeltaBuffer[jointIndex]));
			}

			for (int i = 0; i < jointCount; i++)
			{
				Quaternion delta = jointDeltaBuffer[i];

				NumericsHelpers.ToAxisAngle(delta, out Vector3 axis, out float angle);

				angle = MathF.Min(angle, maxStep);

				if (angle < NumericsHelpers.EPSILON)
				{
					continue;
				}

				Quaternion clampedDelta =
					Quaternion.CreateFromAxisAngle(axis, angle);

				// Re-evaluate FK so parentWorld reflects the deltas already
				// applied to earlier joints in this step (worldRotations is
				// stale for i>0 otherwise).
				ForwardKinematics.Evaluate(
					chain,
					worldPositions,
					worldRotations);

				Quaternion parentWorld = i == 0
					? chain.RootRotation
					: worldRotations[i - 1];

				Quaternion proposedWorld = (clampedDelta * worldRotations[i]);

				Quaternion proposedLocal = (Quaternion.Inverse(parentWorld) * proposedWorld);

				chain.LocalRotations[i] = ConstraintProjection.Clamp(
					proposedLocal,
					chain.RestLocalRotations[i],
					chain.Constraints[i],
					chain.GetBoneDirection(i));
			}
		}

		// ---------------------------------------------------------------
		// Jacobian (analytic, shared formulation with DLS)
		// ---------------------------------------------------------------

		private static int CountColumns(ref IKChainState chain, int jointCount)
		{
			int count = 0;

			for (int i = 0; i < jointCount; i++)
			{
				count += chain.Constraints[i].Type
					== EJointConstraintType.Hinge
						? 1
						: 3;
			}

			return count;
		}

		private void BuildJacobian(
			ref IKChainState chain,
			int jointCount,
			Vector3 target)
		{
			Vector3 endEffector = worldPositions[jointCount];

			int column = 0;

			for (int i = 0; i < jointCount; i++)
			{
				Quaternion worldRotation = worldRotations[i];

				if (chain.Constraints[i].Type == EJointConstraintType.Hinge)
				{
					Quaternion restWorld = (i == 0 ? chain.RootRotation : worldRotations[i - 1] * chain.RestLocalRotations[i]);

					Quaternion frame =
						ConstraintProjection.GetFrameRotation(
							chain.GetBoneDirection(i));

					Vector3 axis = NumericsHelpers.SafeNormalize(
						Vector3.Transform(Vector3.Transform(Vector3.Normalize(chain.Constraints[i].Axis), frame), restWorld),
						Vector3.Transform(chain.GetBoneDirection(i), worldRotation));

					columnJointIndex[column] = i;
					columnAxes[column] = axis;

					jacobianColumns[column] = Vector3.Cross(
						axis,
						endEffector - worldPositions[i]);

					column++;
				}
				else
				{
					for (int axisIndex = 0; axisIndex < 3; axisIndex++)
					{
						Vector3 axis = Vector3.Transform(UnitAxis(axisIndex), worldRotation);

						columnJointIndex[column] = i;
						columnAxes[column] = axis;

						jacobianColumns[column] = Vector3.Cross(
							axis,
							endEffector - worldPositions[i]);

						column++;
					}
				}
			}
		}

		private static Vector3 UnitAxis(int index)
		{
			switch (index)
			{
				case 0: return new Vector3(1f, 0f, 0f);
				case 1: return new Vector3(0f, 1f, 0f);
				default: return new Vector3(0f, 0f, 1f);
			}
		}

		// ---------------------------------------------------------------
		// State
		// ---------------------------------------------------------------

		private Quaternion[] jointDeltaBuffer;

		private void SaveState(ref IKChainState chain, int jointCount)
		{
			for (int i = 0; i < jointCount; i++)
			{
				lineSearchBackup[i] = chain.LocalRotations[i];
			}
		}

		private void RestoreState(ref IKChainState chain, int jointCount)
		{
			for (int i = 0; i < jointCount; i++)
			{
				chain.LocalRotations[i] = lineSearchBackup[i];
			}
		}

		private void EnsureCapacity(int jointCount, int columnCount)
		{
			if (worldPositions == null
				|| worldPositions.Length != jointCount + 1)
			{
				worldPositions = new Vector3[jointCount + 1];
			}

			if (worldRotations == null
				|| worldRotations.Length != jointCount)
			{
				worldRotations = new Quaternion[jointCount];
			}

			if (jacobianColumns == null
				|| jacobianColumns.Length != columnCount)
			{
				jacobianColumns = new Vector3[columnCount];
			}

			if (columnJointIndex == null
				|| columnJointIndex.Length != columnCount)
			{
				columnJointIndex = new int[columnCount];
			}

			if (columnAxes == null
				|| columnAxes.Length != columnCount)
			{
				columnAxes = new Vector3[columnCount];
			}

			if (gradient == null
				|| gradient.Length != columnCount)
			{
				gradient = new float[columnCount];
			}

			if (momentum == null
				|| momentum.Length != columnCount)
			{
				momentum = new float[columnCount];
			}

			if (jointDeltaBuffer == null
				|| jointDeltaBuffer.Length != jointCount)
			{
				jointDeltaBuffer = new Quaternion[jointCount];
			}

			if (lineSearchBackup == null
				|| lineSearchBackup.Length != jointCount)
			{
				lineSearchBackup = new Quaternion[jointCount];
			}
		}
	}
}
