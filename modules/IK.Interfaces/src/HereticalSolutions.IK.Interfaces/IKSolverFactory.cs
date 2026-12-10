namespace HereticalSolutions.IK
{
	/// <summary>
	/// Creates <see cref="IIKSolver"/> instances for IK chains.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Implementations are stateless: each <c>Create*</c> call returns a
	/// fresh, independently usable solver. Solvers carry per-chain iteration
	/// state and are NOT thread-safe, so each concurrently solved chain needs
	/// its own instance.
	/// </para>
	/// <para>
	/// This is the seam through which the framework's DI bootstrap hands
	/// solvers to consumers without exposing the concrete solver types.
	/// </para>
	/// </remarks>
	public interface IKSolverFactory
	{
		/// <summary>
		/// Creates a positional FABRIK solver.
		/// </summary>
		/// <returns>A new <see cref="IIKSolver"/> instance.</returns>
		IIKSolver CreateFabrik();

		/// <summary>
		/// Creates a cyclic coordinate descent (CCD) solver.
		/// </summary>
		/// <returns>A new <see cref="IIKSolver"/> instance.</returns>
		IIKSolver CreateCcd();

		/// <summary>
		/// Creates a damped least squares (Levenberg-Marquardt) solver.
		/// </summary>
		/// <returns>A new <see cref="IIKSolver"/> instance.</returns>
		IIKSolver CreateDampedLeastSquares();

		/// <summary>
		/// Creates a gradient descent solver.
		/// </summary>
		/// <returns>A new <see cref="IIKSolver"/> instance.</returns>
		IIKSolver CreateGradientDescent();

		/// <summary>
		/// Creates an analytic two-bone solver. The solver requires chains of
		/// exactly two joints and reports failure (without modifying the
		/// chain) for any other joint count.
		/// </summary>
		/// <returns>A new <see cref="IIKSolver"/> instance.</returns>
		IIKSolver CreateTwoBone();
	}
}
