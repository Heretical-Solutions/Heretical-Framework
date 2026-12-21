namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// IK solver selection for a chain fill (consumed by the pass
	/// pipeline).
	/// </summary>
	public enum EChainSolver
	{
		/// <summary>
		/// Automatic: two-bone solver when the chain has exactly two joints
		/// (exact, pole controlled, fastest), otherwise FABRIK.
		/// </summary>
		Auto,

		/// <summary>Analytic two-bone solver (exact, pole controlled).</summary>
		TwoBone,

		/// <summary>FABRIK (forward and backward reaching inverse kinematics).</summary>
		Fabrik,

		/// <summary>
		/// Damped least squares — the quality option for longer chains and
		/// the chain-fill rotation-goal landing.
		/// </summary>
		Dls,

		/// <summary>Cyclic coordinate descent.</summary>
		Ccd,

		/// <summary>Gradient descent.</summary>
		GradientDescent
	}
}
