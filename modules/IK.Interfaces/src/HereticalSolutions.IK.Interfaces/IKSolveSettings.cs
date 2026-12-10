namespace HereticalSolutions.IK
{
	/// <summary>
	/// Common solver precision/termination settings.
	/// </summary>
	public struct IKSolveSettings
	{
		/// <summary>
		/// Maximum solver iterations per solve call.
		/// </summary>
		public int MaxIterations;

		/// <summary>
		/// End-effector distance (in world units) below which the chain is
		/// considered to have reached the target.
		/// </summary>
		public float Tolerance;

		/// <summary>
		/// Blend factor of the whole solve, 0..1. Applied by the driving
		/// component when writing results back to transforms; solvers
		/// themselves ignore it.
		/// </summary>
		public float Weight;

		/// <summary>
		/// Default settings: 10 iterations, 1 millimeter tolerance, full weight.
		/// </summary>
		public static IKSolveSettings Default =>
			new IKSolveSettings
			{
				MaxIterations = 10,
				Tolerance = 0.001f,
				Weight = 1f
			};
	}
}
