using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Damped least squares (Levenberg-Marquardt) solver with an analytic
	/// Jacobian.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The Jacobian is computed analytically — for a revolute joint with
	/// world-space axis <c>a</c> at position <c>p</c>, the column is
	/// <c>a x (endEffector - p)</c> — so no finite-difference sampling or
	/// chain save/restore is needed. Hinge joints contribute one column
	/// (their hinge axis), other joints contribute three (their world X, Y
	/// and Z axes).
	/// </para>
	/// <para>
	/// The linear system is solved in task space:
	/// <c>delta = J^T (J J^T + lambda I)^-1 e</c>, a 3x3 system inverted in
	/// closed form. The damping factor adapts between iterations
	/// (Levenberg-Marquardt): it decreases on good progress and increases on
	/// stagnation, within configurable bounds.
	/// </para>
	/// <para>
	/// Deterministic for identical inputs (damping state is recomputed per
	/// solve), allocates only when the chain size changes, and is NOT
	/// thread-safe.
	/// </para>
	/// </remarks>
	public class DampedLeastSquaresSolver : IIKSolver
	{
		private const int MAX_COLUMNS = 3;

		private Vector3[] worldPositions;

		private Quaternion[] worldRotations;

		private Quaternion[] stateBackup;

		private Vector3[] jacobianColumns; // flat: column-major, xyz consecutive

		private float[] deltaAngles;

		private int[] columnJointIndex;

		private Vector3[] columnAxes;

		// ---------------------------------------------------------------
		// Settings
		// ---------------------------------------------------------------

		private float damping = 1e-2f;

		private float minDamping = 1e-6f;

		private float maxDamping = 1e2f;

		private float dampingIncrease = 4f;

		private float dampingDecrease = 0.5f;

		private float stepScale = 1f;

		private float maxStepDegrees = 30f;

		/// <summary>
		/// Initial Levenberg-Marquardt damping factor per solve. Higher
		/// values trade convergence speed for smoothness near singularities.
		/// </summary>
		public float Damping
		{
			get => damping;
			set => damping = MathF.Max(0f, value);
		}

		/// <summary>
		/// Lower bound of the adaptive damping factor.
		/// </summary>
		public float MinDamping
		{
			get => minDamping;
			set => minDamping = MathF.Max(0f, value);
		}

		/// <summary>
		/// Upper bound of the adaptive damping factor.
		/// </summary>
		public float MaxDamping
		{
			get => maxDamping;
			set => maxDamping = MathF.Max(1e-6f, value);
		}

		/// <summary>
		/// Factor by which damping grows when an iteration makes no
		/// progress. Must be greater than 1.
		/// </summary>
		public float DampingIncrease
		{
			get => dampingIncrease;
			set => dampingIncrease = MathF.Max(1.0001f, value);
		}

		/// <summary>
		/// Factor by which damping shrinks when an iteration makes progress.
		/// Must be in (0, 1).
		/// </summary>
		public float DampingDecrease
		{
			get => dampingDecrease;
			set => dampingDecrease = NumericsHelpers.Clamp(value, 0.0001f, 0.9999f);
		}

		/// <summary>
		/// Global step size multiplier applied to the computed joint deltas.
		/// Values below 1 give smoother but slower convergence.
		/// </summary>
		public float StepScale
		{
			get => stepScale;
			set => stepScale = MathF.Max(0.001f, value);
		}

		/// <summary>
		/// Maximum rotation applied to a single joint per iteration,
		/// in degrees. Kept as a safety net for extreme configurations;
		/// the primary overshoot control is the Levenberg-Marquardt step
		/// rejection (a step that increases the error is reverted and
		/// retried with higher damping).
		/// </summary>
		public float MaxStepDegrees
		{
			get => maxStepDegrees;
			set => maxStepDegrees = MathF.Max(0.01f, value);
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

			ForwardKinematics.Evaluate(chain, worldPositions, worldRotations);

			float error = Vector3.Distance(worldPositions[jointCount], target);

			float lambda = damping;

			int iteration = 0;

			while (iteration < settings.MaxIterations
				&& error > settings.Tolerance)
			{
				iteration++;

				// Snapshot the current DOFs so a step that increases the
				// error can be reverted (Levenberg-Marquardt rejection).
				SaveState(ref chain, jointCount);

				BuildJacobian(ref chain, jointCount, columnCount);

				Vector3 errorVector = target - worldPositions[jointCount];

				// Solve (J J^T + lambda I) y = e in task space (3x3,
				// closed form), then delta = J^T y.
				Vector3 y = SolveDampedTaskSpace(
					columnCount,
					errorVector,
					lambda);

				for (int c = 0; c < columnCount; c++)
				{
					Vector3 column = GetColumn(c);

					deltaAngles[c] = Vector3.Dot(column, y);
				}

				ApplyDeltas(
					ref chain,
					columnCount,
					jointCount,
					NumericsHelpers.DegToRad(maxStepDegrees));

				ForwardKinematics.Evaluate(
					chain,
					worldPositions,
					worldRotations);

				float newError = Vector3.Distance(
					worldPositions[jointCount],
					target);

				if (newError < error)
				{
					lambda = MathF.Max(minDamping, lambda * dampingDecrease);

					error = newError;
				}
				else
				{
					// Reject the step: revert and retry with more damping.
					RestoreState(ref chain, jointCount);

					ForwardKinematics.Evaluate(
						chain,
						worldPositions,
						worldRotations);

					lambda = MathF.Min(maxDamping, lambda * dampingIncrease);
				}
			}

			LastIterationCount = iteration;
			LastError = error;

			RotationGoal.Apply(ref chain, goal);

			return error <= settings.Tolerance;
		}

		// ---------------------------------------------------------------
		// Jacobian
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

		/// <summary>
		/// Builds the analytic Jacobian: column <c>c</c> is
		/// <c>axis x (endEffector - jointPosition)</c>.
		/// </summary>
		private void BuildJacobian(
			ref IKChainState chain,
			int jointCount,
			int columnCount)
		{
			Vector3 endEffector = worldPositions[jointCount];

			int column = 0;

			for (int i = 0; i < jointCount; i++)
			{
				Quaternion worldRotation = worldRotations[i];

				if (chain.Constraints[i].Type == EJointConstraintType.Hinge)
				{
					// The hinge axis is authored in the constraint frame
					// (bone along +Z). Carry it to world space: constraint
					// frame -> rest local frame -> world.
					Quaternion restWorld = (i == 0 ? chain.RootRotation : worldRotations[i - 1] * chain.RestLocalRotations[i]);

					Quaternion frame = ConstraintProjection.GetFrameRotation(
						chain.GetBoneDirection(i));

					Vector3 axis = NumericsHelpers.SafeNormalize(
						Vector3.Transform(Vector3.Transform(Vector3.Normalize(chain.Constraints[i].Axis), frame), restWorld),
						Vector3.Transform(chain.GetBoneDirection(i), worldRotation));

					columnJointIndex[column] = i;
					columnAxes[column] = axis;

					SetColumn(
						column,
						Vector3.Cross(axis, endEffector - worldPositions[i]));

					column++;
				}
				else
				{
					for (int axisIndex = 0; axisIndex < MAX_COLUMNS; axisIndex++)
					{
						Vector3 axis = Vector3.Transform(UnitAxis(axisIndex), worldRotation);

						columnJointIndex[column] = i;
						columnAxes[column] = axis;

						SetColumn(
							column,
							Vector3.Cross(
								axis,
								endEffector - worldPositions[i]));

						column++;
					}
				}
			}
		}

		/// <summary>
		/// Applies the solved per-column angle deltas to the chain joints,
		/// clamped by the adaptive per-step cap and joint constraints.
		/// </summary>
		private void ApplyDeltas(
			ref IKChainState chain,
			int columnCount,
			int jointCount,
			float stepCapRadians)
		{
			float maxStep = stepCapRadians;

			// Accumulate per-joint rotations.
			Quaternion[] deltas = AccumulateJointDeltas(
				columnCount,
				jointCount);

			for (int i = 0; i < jointCount; i++)
			{
				Quaternion delta = deltas[i];

				NumericsHelpers.ToAxisAngle(delta, out Vector3 axis, out float angle);

				angle = MathF.Min(angle, maxStep);

				if (angle < NumericsHelpers.EPSILON)
				{
					continue;
				}

				Quaternion clampedDelta = Quaternion.CreateFromAxisAngle(axis, angle);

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

		private Quaternion[] jointDeltaBuffer;

		private Quaternion[] AccumulateJointDeltas(
			int columnCount,
			int jointCount)
		{
			if (jointDeltaBuffer == null
				|| jointDeltaBuffer.Length != jointCount)
			{
				jointDeltaBuffer = new Quaternion[jointCount];
			}

			for (int i = 0; i < jointCount; i++)
			{
				jointDeltaBuffer[i] = Quaternion.Identity;
			}

			for (int c = 0; c < columnCount; c++)
			{
				float angle = deltaAngles[c] * stepScale;

				if (MathF.Abs(angle) < 1e-12f)
				{
					continue;
				}

				int jointIndex = columnJointIndex[c];

				jointDeltaBuffer[jointIndex] = Quaternion.Normalize(
					(Quaternion.CreateFromAxisAngle(columnAxes[c], angle) * jointDeltaBuffer[jointIndex]));
			}

			return jointDeltaBuffer;
		}

		// ---------------------------------------------------------------
		// Task-space linear solve
		// ---------------------------------------------------------------

		/// <summary>
		/// Solves <c>(J J^T + lambda I) y = e</c> in closed form for the 3x3
		/// case, where J is given implicitly by its columns.
		/// </summary>
		private Vector3 SolveDampedTaskSpace(
			int columnCount,
			Vector3 e,
			float lambda)
		{
			// G = J J^T (3x3, symmetric).
			float g00 = 0f, g01 = 0f, g02 = 0f;
			float g11 = 0f, g12 = 0f, g22 = 0f;

			for (int c = 0; c < columnCount; c++)
			{
				Vector3 column = GetColumn(c);

				g00 += column.X * column.X;
				g01 += column.X * column.Y;
				g02 += column.X * column.Z;
				g11 += column.Y * column.Y;
				g12 += column.Y * column.Z;
				g22 += column.Z * column.Z;
			}

			g00 += lambda;
			g11 += lambda;
			g22 += lambda;

			Vector3 b = e;

			// Closed-form inverse of the symmetric 3x3.
			float c01 = g01;
			float c02 = g02;
			float c12 = g12;

			float det =
				g00 * (g11 * g22 - c12 * c12)
				- c01 * (c01 * g22 - c12 * c02)
				+ c02 * (c01 * c12 - g11 * c02);

			if (MathF.Abs(det) < 1e-20f)
			{
				// Singular even after damping: no useful direction.
				return Vector3.Zero;
			}

			float invDet = 1f / det;

			float m00 = (g11 * g22 - c12 * c12) * invDet;
			float m01 = (c02 * c12 - c01 * g22) * invDet;
			float m02 = (c01 * c12 - c02 * g11) * invDet;
			float m11 = (g00 * g22 - c02 * c02) * invDet;
			float m12 = (c01 * c02 - g00 * c12) * invDet;
			float m22 = (g00 * g11 - c01 * c01) * invDet;

			return new Vector3(
				m00 * b.X + m01 * b.Y + m02 * b.Z,
				m01 * b.X + m11 * b.Y + m12 * b.Z,
				m02 * b.X + m12 * b.Y + m22 * b.Z);
		}

		// ---------------------------------------------------------------
		// Helpers
		// ---------------------------------------------------------------

		private static Vector3 UnitAxis(int index)
		{
			switch (index)
			{
				case 0: return new Vector3(1f, 0f, 0f);
				case 1: return new Vector3(0f, 1f, 0f);
				default: return new Vector3(0f, 0f, 1f);
			}
		}

		private Vector3 GetColumn(int index)
		{
			return jacobianColumns[index];
		}

		private void SetColumn(int index, Vector3 value)
		{
			jacobianColumns[index] = value;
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

			if (deltaAngles == null
				|| deltaAngles.Length != columnCount)
			{
				deltaAngles = new float[columnCount];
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

			if (stateBackup == null
				|| stateBackup.Length != jointCount)
			{
				stateBackup = new Quaternion[jointCount];
			}
		}

		private void SaveState(ref IKChainState chain, int jointCount)
		{
			for (int i = 0; i < jointCount; i++)
			{
				stateBackup[i] = chain.LocalRotations[i];
			}
		}

		private void RestoreState(ref IKChainState chain, int jointCount)
		{
			for (int i = 0; i < jointCount; i++)
			{
				chain.LocalRotations[i] = stateBackup[i];
			}
		}
	}
}
