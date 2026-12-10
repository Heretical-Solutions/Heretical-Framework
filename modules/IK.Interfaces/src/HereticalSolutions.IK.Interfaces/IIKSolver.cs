namespace HereticalSolutions.IK
{
	/// <summary>
	/// An inverse kinematics solver operating on a chain state.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Implementations are deterministic for identical inputs and do not
	/// allocate in steady state (internal buffers are allocated once, on the
	/// first solve of a given chain size).
	/// </para>
	/// <para>
	/// Implementations are NOT thread-safe.
	/// </para>
	/// </remarks>
	public interface IIKSolver
	{
		/// <summary>
		/// Iterates the chain toward the goal, modifying
		/// <paramref name="chain"/> in place.
		/// </summary>
		/// <param name="chain">The chain state to solve.</param>
		/// <param name="goal">The target to solve toward.</param>
		/// <param name="settings">Precision/termination settings.</param>
		/// <returns>
		/// True if the end effector is within
		/// <see cref="IKSolveSettings.Tolerance"/> of the goal position after
		/// the solve; false otherwise (e.g. unreachable target or iteration
		/// limit hit).
		/// </returns>
		bool Solve(
			ref IKChainState chain,
			in IKGoal goal,
			in IKSolveSettings settings);

		/// <summary>
		/// Number of iterations performed by the last <see cref="Solve"/> call.
		/// </summary>
		int LastIterationCount { get; }

		/// <summary>
		/// End-effector distance to the goal position after the last
		/// <see cref="Solve"/> call.
		/// </summary>
		float LastError { get; }
	}
}
