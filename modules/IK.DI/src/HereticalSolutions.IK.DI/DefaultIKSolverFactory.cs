namespace HereticalSolutions.IK.DI
{
	/// <summary>
	/// Default <see cref="IKSolverFactory"/> implementation. Returns a fresh
	/// concrete solver per call.
	/// </summary>
	public class DefaultIKSolverFactory : IKSolverFactory
	{
		/// <inheritdoc/>
		public IIKSolver CreateFabrik()
		{
			return new FabrikSolver();
		}

		/// <inheritdoc/>
		public IIKSolver CreateCcd()
		{
			return new CcdSolver();
		}

		/// <inheritdoc/>
		public IIKSolver CreateDampedLeastSquares()
		{
			return new DampedLeastSquaresSolver();
		}

		/// <inheritdoc/>
		public IIKSolver CreateGradientDescent()
		{
			return new GradientDescentSolver();
		}

		/// <inheritdoc/>
		public IIKSolver CreateTwoBone()
		{
			return new TwoBoneSolver();
		}
	}
}
