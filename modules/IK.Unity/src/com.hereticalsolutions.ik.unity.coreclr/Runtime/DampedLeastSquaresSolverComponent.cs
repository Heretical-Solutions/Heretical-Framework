using UnityEngine;

namespace HereticalSolutions.IK.Unity
{
	/// <summary>
	/// Damped least squares solver component — smooth, high-quality motion.
	/// </summary>
	[AddComponentMenu("Heretical/IK/Damped Least Squares Solver")]
	public class DampedLeastSquaresSolverComponent : AIKSolverComponent
	{
		[Header("DLS settings")]

		[SerializeField]
		private float damping = 1e-2f;

		[SerializeField]
		private float maxStepDegrees = 30f;

		[SerializeField]
		private float stepScale = 1f;

		protected override IIKSolver CreateSolver()
		{
			return new DampedLeastSquaresSolver
			{
				Damping = damping,
				MaxStepDegrees = maxStepDegrees,
				StepScale = stepScale
			};
		}
	}
}
